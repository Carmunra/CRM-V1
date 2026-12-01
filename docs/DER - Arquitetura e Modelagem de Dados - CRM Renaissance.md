# Arquitetura de Software e Modelagem de Dados (DER) — CRM Renaissance

**Versão:** 1.1 (Atualizada com Tabela de Interações/Logs Comerciais)  
**Status:** Consolidado com Fluxo Excalidraw e UX/UI  
**Empresa:** Renaissance (Cosméticos / Exportação)  

---

## 1. Visão Geral da Arquitetura

* **Banco de Dados Relacional (PostgreSQL):** Garante integridade transacional (ACID) para travas críticas (estoque, reserva de pedidos, liberação financeira) e suporte a `JSONB` para metadados regulatórios flexíveis.
* **Armazenamento de Arquivos (Object Storage — AWS S3 / Cloudflare R2):** Bucket privado com acesso via URLs assinadas (*presigned URLs*) para contratos jurídicos, comprovantes SWIFT, *Commercial Invoices*, *Packing Lists* e certificados sanitários.
* **Segurança e Permissões (RBAC + RLS):** Controle de acesso baseado em departamento na camada de API e isolamento no banco para dados sensíveis de RH e Jurídico.

---

## 2. Fluxo de Entidades e Relacionamentos

```text
[USUÁRIOS]
   ├── (Vendas) ────> [LEADS / CLIENTES] ──> [OPORTUNIDADES] ──> [INTERAÇÕES / FEEDBACKS]
   │                                                │
   ├── (Logística) ─> [PRODUTOS / ESTOQUE] ◄────────┤ (Consulta Saldo & Cubagem)
   │                        │                       ▼
   │                        │               [INVOICES (Rascunho / Final)]
   │                        │                  │              │
   ├── (Financeiro) ────────┴──────────> [PAGAMENTOS]   [ORDENS LOGÍSTICAS]
   │                                                          │
   ├── (Jurídico) ──> [CONTRATOS CORPORATIVOS]                ▼
   │              └──> [REGISTROS SANITÁRIOS] ◄── [VÍNCULO PRODUTO / PAÍS]
   │
   └── (RH) ────────> [COLABORADORES & PJ] ────> [CONTRATOS RH & FÉRIAS]
```

---

## 3. Dicionário de Dados (Tabelas e Campos)

### Bloco A: Núcleo, Usuários e Auditoria
* **`usuarios`**:
  * `id` (UUID, PK), `nome`, `email` (Unique), `senha_hash`, `departamento` (`VENDAS`, `LOGISTICA`, `FINANCEIRO`, `ADM`, `RH`, `JURIDICO`), `ativo` (Boolean), `criado_em`.
* **`configuracoes_empresa` (Dados Emitente — Renaissance)**:
  * `id` (UUID, PK), `razao_social`, `nome_fantasia`, `cnpj`, `inscricao_estadual`, `endereco_completo`, `telefone`, `email_contato`, `dados_bancarios_internacionais` (Swift/IBAN), `logo_url`. *(Utilizado para preencher automaticamente o cabeçalho das Invoices).*
* **`logs_auditoria`**:
  * `id` (UUID, PK), `usuario_id` (FK), `entidade`, `entidade_id`, `acao`, `dados_anteriores` (JSONB), `dados_novos` (JSONB), `criado_em`.

---

### Bloco B: Catálogo, Estoque, Cubagem e Prazos (Logística)
* **`produtos`**:
  * `id` (UUID, PK), `sku` (Unique), `nome`, `descricao_internacional` (EN/ES), `categoria`, `ncm`, `preco_tabela_usd`
  * **Dimensões Unitárias e de Caixa (Cubagem):**
    * `peso_liquido_unit_g` (Decimal)
    * `unidades_por_caixa` (Integer)
    * `caixa_comprimento_cm` (Decimal)
    * `caixa_largura_cm` (Decimal)
    * `caixa_altura_cm` (Decimal)
    * `caixa_peso_bruto_kg` (Decimal)
  * `ativo` (Boolean).
* **`estoque_galpao`**:
  * `id` (UUID, PK), `produto_id` (FK), `quantidade_fisica` (Integer), `quantidade_reservada` (Integer), `lote`, `data_validade`, `atualizado_em`.
* **`prazos_padronizados`**:
  * `id` (UUID, PK), `pais_destino` (ISO Code), `modal` (`AEREO`, `MARITIMO`, `RODOVIARIO`), `dias_uteis_estimados` (Integer), `observacoes`.

---

### Bloco C: Comercial (Vendas, Pipeline, Logs & Invoice)
* **`clientes`**:
  * `id` (UUID, PK), `razao_social`, `nome_fantasia`, `tax_id_cnpj`, `pais`, `endereco_faturamento`, `endereco_entrega_padrao`, `contato_nome`, `contato_email`, `contato_telefone`, `vendedor_responsavel_id` (FK `usuarios`).
* **`oportunidades`**:
  * `id` (UUID, PK), `cliente_id` (FK), `vendedor_id` (FK), `etapa` (`PROSPECCAO`, `ABORDAGEM`, `CONVERSA`, `PROPOSTA_ENVIADA`, `NEGOCIACAO`, `FECHADO_GANHO`, `PAUSADO`, `ENCERRADO`), `data_followup` *(obrigatório se PAUSADO)*, `motivo_perda` *(obrigatório se ENCERRADO)*, `criado_em`, `atualizado_em`.
* **`oportunidade_interacoes` (Logs e Feedbacks do Vendedor)**:
  * `id` (UUID, PK), `oportunidade_id` (FK `oportunidades`), `vendedor_id` (FK `usuarios`), `canal_contato` (`EMAIL`, `TELEFONE`, `WHATSAPP`, `LINKEDIN`, `REUNIAO`, `OUTROS`), `etapa_no_momento` (String), `feedback_texto` (Text), `criado_em` (Timestamp). *(Base de dados para os Reports Diário e Semanal).*
* **`invoices` (Rascunho e Pedido Final)**:
  * `id` (UUID, PK), `codigo_invoice` (Unique, ex: `INV-2026-001`), `oportunidade_id` (FK), `cliente_id` (FK)
  * `status` (`RASCUNHO`, `AGUARDANDO_APROVACAO_ADM`, `AGUARDANDO_PRAZO_LOGISTICA`, `EMITIDA_AGUARDANDO_PAGAMENTO`, `PAGA_LIBERADA`, `CANCELADA`)
  * **Dados da Empresa (Snapshot da Renaissance no ato da emissão):**
    * `emitente_dados_snapshot` (JSONB contendo Razão Social, CNPJ, Endereço, Dados Bancários/SWIFT)
  * **Dados do Cliente e Entrega:**
    * `cliente_dados_snapshot` (JSONB contendo Razão Social, Tax ID, Contato)
    * `local_entrega_endereco` (Text), `local_entrega_cidade`, `local_entrega_pais`, `local_entrega_cep`
  * **Frete e Transporte:**
    * `tipo_frete_modal` (`AEREO`, `MARITIMO`, `RODOVIARIO`, `COURIER`)
    * `incoterm` (`EXW`, `FOB`, `CIF`, `DDP`, `DAP`)
    * `transportadora_nome` (String)
    * `prazo_entrega_dias` (Integer)
  * **Valores:**
    * `moeda` (`USD`, `EUR`, `BRL`), `valor_produtos`, `valor_frete`, `desconto_percentual`, `valor_total`
    * `aprovado_adm_por` (FK `usuarios`, nullable), `emitida_em`.
* **`invoice_itens`**:
  * `id` (UUID, PK), `invoice_id` (FK), `produto_id` (FK), `quantidade_unidades` (Integer), `quantidade_caixas_estimada` (Decimal), `cubagem_total_m3` (Decimal), `preco_unitario_acordado`, `tinha_estoque_na_cotacao` (Boolean), `prazo_item_dias` (Integer).

---

### Bloco D: Financeiro (Trava de Liberação)
* **`pagamentos_invoice`**:
  * `id` (UUID, PK), `invoice_id` (FK Unique), `status` (`PENDENTE`, `CONFIRMADO`)
  * `valor_recebido`, `moeda_recebida`, `taxa_cambio`, `conta_bancaria_destino`
  * `comprovante_swift_url`, `data_compensacao`, `confirmado_por` (FK `usuarios`), `liberado_logistica_em`.

---

### Bloco E: Operação Logística & Conformidade Produto/País
* **`ordens_logisticas`**:
  * `id` (UUID, PK), `invoice_id` (FK Unique — *criada apenas após `pagamentos_invoice.status == CONFIRMADO`*)
  * `status` (`AGUARDANDO_SEPARACAO`, `EM_SEPARACAO`, `EXPEDIDO_EM_TRANSITO`, `OCORRENCIA_ENTREGA`, `ENTREGUE`)
  * `transportadora_nome`, `codigo_rastreio_awb_bl`, `data_expedicao`, `previsao_entrega`, `data_entrega_real`, `comprovante_pod_url`.
* **`ocorrencias_logisticas`**:
  * `id` (UUID, PK), `ordem_logistica_id` (FK), `tipo` (`RETENCAO_ADUANEIRA`, `ATRASO_EMBARQUE`, `DOCUMENTACAO`, `AVARIA_EXTRAVIO`), `descricao`, `plano_acao`, `resolvido` (Boolean), `criado_por` (FK), `criado_em`.

---

### Bloco F: Jurídico & Regulatório (ANVISA e Órgãos Estrangeiros)
* **`registros_sanitarios` (Vínculo Produto / País)**:
  * `id` (UUID, PK), `produto_id` (FK), `pais_destino` (ISO Code), `orgao_regulador` (`ANVISA`, `FDA`, `CPNP`, `INVIMA`, `OUTROS`), `numero_registro`, `status` (`VALIDO`, `EM_RENOVACAO`, `VENCIDO`, `NAO_APLICAVEL`), `data_emissao`, `data_validade`, `arquivo_url`.
* **`contratos_juridico`**:
  * `id` (UUID, PK), `titulo`, `categoria` (`CLIENTE`, `FORNECEDOR`, `TRANSPORTADORA_EXTERNA`, `DISTRIBUIDOR`, `OUTROS`), `parte_envolvida`, `pais`, `status` (`ELABORACAO`, `REVISAO`, `ASSINADO`, `VENCIDO`), `data_assinatura`, `data_vencimento`, `alerta_dias_antes` (Integer), `arquivo_url`.

---

### Bloco G: Recursos Humanos (RH)
* **`pessoas_rh`**:
  * `id` (UUID, PK), `tipo_vinculo` (`CLT`, `PJ`), `nome_completo`, `cpf_cnpj`, `cargo`, `departamento`, `salario_ou_valor_mensal`, `data_admissao`, `status` (`ATIVO`, `INATIVO`).
* **`contratos_rh`**:
  * `id` (UUID, PK), `pessoa_id` (FK), `tipo_contrato`, `data_inicio`, `data_fim` (nullable), `arquivo_url`.
* **`ferias_rh`**:
  * `id` (UUID, PK), `pessoa_id` (FK), `periodo_aquisitivo_inicio`, `periodo_aquisitivo_fim`, `data_inicio_gozo`, `data_fim_gozo`, `dias_solicitados` (Integer), `status` (`SOLICITADA`, `APROVADA`, `EM_ANDAMENTO`, `CONCLUIDA`, `RECUSADA`), `aprovado_por` (FK `usuarios`).

---

## 4. Regras de Integridade e Validação Cruzada

1. **Snapshot Imutável da Invoice:** Ao mudar de `RASCUNHO` para `EMITIDA_AGUARDANDO_PAGAMENTO`, os dados da Renaissance (`emitente_dados_snapshot`) e do cliente (`cliente_dados_snapshot`) são gravados em JSON dentro da própria Invoice. Se a Renaissance mudar de endereço ou conta bancária no futuro, Invoices antigas mantêm o histórico fiel.
2. **Cálculo Automático de Cubagem:** Com base em `unidades_por_caixa` e nas dimensões (`comprimento x largura x altura`) do **Bloco B**, o rascunho da Invoice calcula automaticamente a quantidade de caixas e o volume total em $m^3$ para facilitar a cotação do frete internacional.
3. **Validação Cruzada Ordem Logística $\rightarrow$ Registros Sanitários:** Tanto na geração da Invoice quanto na criação da `ordem_logistica`, o sistema cruza os `produto_id` com o `local_entrega_pais` na tabela `registros_sanitarios`. Se algum item não possuir registro `VALIDO` para o país de destino, um alerta bloqueante/preventivo é disparado para evitar apreensão alfandegária.
4. **Trava Financeira:** A criação de registros em `ordens_logisticas` é bloqueada em nível de serviço e banco enquanto `pagamentos_invoice.status` não for `CONFIRMADO`.
5. **Logs Comerciais Imutáveis (`oportunidade_interacoes`):** Registros de interação/feedback inseridos pelo vendedor são *append-only* (somente inserção), garantindo rastreabilidade fiel para os relatórios diários e semanais.