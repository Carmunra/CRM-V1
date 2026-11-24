# PRD — CRM Corporativo Renaissance

**Versão:** 2.1 (Atualizada com Logs Comerciais e Reports)  
**Status:** Aprovado para Arquitetura e Desenvolvimento  
**Empresa:** Renaissance (Setor de Cosméticos / Exportação)  

---

## 1. Visão Geral do Produto

O CRM Renaissance é uma plataforma centralizada para gestão operacional, comercial, regulatória e administrativa da empresa. O sistema conecta a jornada comercial de exportação de cosméticos — desde a prospecção até a entrega internacional — com controle de estoque/prazos padronizados, trava financeira rígida e módulos departamentais isolados por permissão (RH, Jurídico/Regulatório e Administrativo).

### 1.1 Objetivos Principais

* Agilizar a negociação comercial permitindo rascunhos de *Invoice* baseados em estoque em tempo real e prazos logísticos pré-padronizados, acionando a Logística apenas para itens sem estoque ou cotações específicas.
* Garantir rastreabilidade completa das abordagens comerciais por meio de logs de feedback por oportunidade e geração automatizada de relatórios diários e semanais de vendas.
* Garantir que nenhuma separação no galpão ocorra antes da confirmação bancária de pagamento.
* Controlar operações de transporte internacional terceirizado, prevendo gestão de exceções aduaneiras e de trânsito.
* Centralizar o repositório de contratos e conformidade sanitária internacional (ANVISA e órgãos equivalentes de cada país de destino), além da gestão de pessoas (CLT/PJ e férias).

---

## 2. Perfis de Acesso e Permissões (RBAC)

| Perfil | Módulos Acessíveis | Permissões Principais |
| :--- | :--- | :--- |
| **Vendedor** | Vendas (Pipeline, Clientes, Consulta de Estoque/Prazos, Reports) | Cadastrar leads, registrar logs/feedbacks de contato, mover cards, gerar **Report Diário e Semanal**, gerar **rascunho de *Invoice***, solicitar prazo para itens sem estoque, solicitar aprovação de desconto e emitir *Invoice* final. |
| **Logística** | Logística, Vendas (Apenas solicitações de prazo/frete) | Gerenciar estoque do galpão e tabela de prazos padronizados; responder cotações de itens sem estoque; gerenciar separação, expedição e rastreio internacional. |
| **Financeiro** | Financeiro, Vendas (Leitura de *Invoices*) | Validar recebimentos em conta, anexar comprovantes e acionar o gatilho **"Liberado para Logística"**. |
| **Administrativo / Diretoria** | Todos os módulos (Dashboard Geral) | Aprovar margens/preços na fase de negociação; visualizar KPIs consolidados e reports comerciais da empresa. |
| **Recursos Humanos (RH)** | Recursos Humanos | Gerenciar cadastros de funcionários (CLT) e prestadores (PJ), contratos internos e fluxo de solicitação/controle de férias. |
| **Jurídico & Regulatório** | Jurídico | Gerenciar contratos corporativos/transportadoras e repositório de registros sanitários internacionais (ANVISA e órgãos estrangeiros). |

---

## 3. Fluxo Principal: Vendas $\rightarrow$ Financeiro $\rightarrow$ Logística

```text
[Prospecção] ➔ [Abordagem (Logs/Feedback)] ➔ [Conversa] ➔ [Proposta Enviada] ➔ [Negociação / Rascunho de Invoice]
                                                                                     │
                                                  ┌──────────────────────────────────┴──────────────────────────────────┐
                                                  ▼ (Se houver item SEM estoque)                                        ▼ (Se houver desconto)
                                    [Consulta de Prazo: Logística]                                        [Alçada de Preço: Administrativo]
                                                  │                                                                     │
                                                  └──────────────────────────────────┬──────────────────────────────────┘
                                                                                     ▼
[Fechado / Ganho (Invoice Final)] ➔ [Financeiro: Aguardando Pagamento] ➔ [Pagamento Confirmado]
                                                                                     │
                                                                                     ▼
[Logística: Aguardando Separação] ➔ [Em Separação] ➔ [Expedido / Em Trânsito] ➔ [Entregue]
                                                              │
                                                              ▼ (Exceção Aduaneira / Transporte)
                                                   [Ocorrência / Problema na Entrega]
```

---

## 4. Requisitos Funcionais por Módulo

### 4.1 Módulo de Vendas (Pipeline, Logs, Reports & Invoice)

#### Etapas da Pipeline (Funil Comercial)
1. **Prospecção:** Cadastro inicial de possíveis clientes internacionais (leads).
2. **Abordagem:** Registro de tentativas de contato (e-mail, telefone, LinkedIn, WhatsApp) com histórico escrito de feedback.
3. **Conversa:** Lead engajado; levantamento de catálogo de cosméticos e volumes.
4. **Proposta Enviada:** Envio da oferta comercial inicial.
5. **Negociação (Rascunho de *Invoice*):**
   * O vendedor cria o **Rascunho da *Invoice*** selecionando os cosméticos e quantidades.
   * **Cálculo Automático de Prazo/Estoque:** O sistema consulta o saldo do galpão mantido pela Logística. Para produtos em estoque, o prazo de entrega padronizado (por país/região) é preenchido automaticamente.
   * **Gatilho Condicional de Logística:** Apenas se algum produto selecionado estiver **sem estoque** (ou exigir frete especial), o sistema abre uma solicitação de prazo/reposição para a Logística.
   * **Alçada Administrativa:** Caso o vendedor negocie preço/desconto fora da tabela padrão, o card exige aprovação do perfil Administrativo.
6. **Fechado / Ganho:** Após aprovação do cliente, o rascunho é convertido na **Invoice Final (Pedido)** e enviado ao Financeiro.
7. **Etapas de Saída (Não-Conversão):**
   * **Contato Pausado:** Exige data agendada de *follow-up* e registro de feedback.
   * **Contato Encerrado:** Exige motivo de perda obrigatório e registro de feedback.

#### Histórico de Feedbacks e Reports Comerciais
* **Timeline de Interações (Logs do Vendedor):** Cada card na pipeline possui uma linha do tempo cronológica onde o vendedor registra o canal utilizado e o feedback detalhado de cada contato realizado.
* **Report Diário de Contatos:** Funcionalidade no painel do vendedor que compila automaticamente todos os contatos, feedbacks escritos e movimentações feitas no dia corrente (exportável em PDF/Excel).
* **Report Semanal de Performance:** Relatório consolidado da semana com métricas de prospecção, avanço de funil, rascunhos/Invoices gerados, contatos pausados/encerrados e resumo dos feedbacks registrados.

#### Regras de Negócio — Vendas
* **RN-V01 (Rascunho e Trava de Estoque):** O vendedor pode gerar e editar o rascunho da *Invoice* livremente durante a negociação utilizando os prazos padronizados dos itens em estoque. A conversão para *Invoice Final* só é bloqueada se houver itens sem estoque ainda sem resposta de prazo da Logística ou descontos pendentes de aprovação do Administrativo.
* **RN-V02:** Ao emitir a *Invoice Final*, o sistema reserva virtualmente os itens no estoque e envia o pedido para a fila do **Financeiro** com status `Aguardando Pagamento`.
* **RN-V03 (Imutabilidade de Feedbacks):** Os logs de interação/feedback registrados pelo vendedor nos cards não podem ser excluídos após o envio, garantindo integridade para os relatórios diários e semanais.

---

### 4.2 Módulo Financeiro (Trava de Liberação)

#### Funcionalidades
* Fila de *Invoices* emitidas aguardando compensação bancária.
* Registro de pagamento (data da compensação, conta de destino, moeda/valor recebido e anexo de comprovante/SWIFT).
* Botão de ação: **Confirmar Pagamento e Liberar para Logística**.

#### Regras de Negócio — Financeiro
* **RN-F01 (Trava Absoluta):** A Logística **não** inicia a separação física enquanto o status financeiro não for alterado para `Pagamento Confirmado`.
* **RN-F02:** Ao confirmar o pagamento em conta, o sistema notifica a Logística e move o pedido para a fila operacional do galpão.

---

### 4.3 Módulo de Logística (Estoque, Galpão e Entrega Internacional)

#### Funcionalidades
* **Gestão de Estoque e Prazos Padronizados:** Cadastro de saldo de produtos no galpão e configuração da matriz de prazos padrão de entrega por destino/modal.
* **Fila de Cotação/Prazo (Exceção de Estoque):** Recebimento de solicitações de Vendas exclusivamente quando um rascunho de *Invoice* inclui itens sem estoque.
* **Gestão de Expedição Internacional:** Controle operacional da carga com transportadora externa cotada.
* **Gestão de Ocorrências:** Registro de incidentes durante o transporte internacional (retenção alfandegária, atraso de embarque, divergência documental).

#### Status Operacionais da Logística
1. **Aguardando Separação:** Pedido recém-liberado pelo Financeiro.
2. **Em Separação:** Equipe do galpão separando e embalando os cosméticos.
3. **Expedido / Em Trânsito:** Carga coletada pela transportadora externa (exige código de rastreio / *AWB* / *BL* e dados da transportadora).
4. **Ocorrência / Problema na Entrega:** Acionado em caso de bloqueio aduaneiro, extravio ou atraso internacional. Exige descrição do ocorrido, plano de ação e notifica Vendas e Administrativo.
5. **Entregue:** Confirmação final de recebimento pelo cliente (com anexo de comprovante de entrega / *POD*).

#### Regras de Negócio — Logística
* **RN-L01:** A baixa definitiva do estoque físico ocorre na transição para `Em Separação`.
* **RN-L02:** Enquanto um pedido estiver em `Ocorrência / Problema na Entrega`, o card fica destacado em alerta vermelho no Dashboard Administrativo.

---

### 4.4 Módulo Administrativo (Dashboard Geral)

* **Indicadores Comerciais:** Funil de vendas, rascunhos em negociação, *Invoices* emitidas no mês, motivos de perda/pausa e visualização dos reports diários/semanais dos vendedores.
* **Indicadores Financeiros:** Total faturado vs. compensado em conta e *Invoices* pendentes.
* **Indicadores Logísticos:** Nível de estoque crítico, pedidos em separação, cargas em trânsito e alertas ativos de ocorrências internacionais.
* **Central de Aprovações:** Fila rápida para aprovar descontos/condições comerciais solicitados por Vendas.

---

### 4.5 Módulo de Recursos Humanos (RH)

* **Cadastro de Pessoas:** Base unificada de funcionários internos (CLT) e prestadores de serviços (PJ), com dados contratuais, remuneração e documentos anexos.
* **Gestão de Contratos Individuais:** Controle de vigência, renovações e rescisões de prestadores e colaboradores.
* **Controle de Férias:**
  * Cálculo e visualização de período aquisitivo e saldo de dias disponíveis por colaborador.
  * Fluxo de solicitação, agendamento e aprovação de férias pelo RH/Gestão.
  * Calendário visual de ausências programadas da equipe para evitar conflitos operacionais.

---

### 4.6 Módulo Jurídico & Regulatório (Cosméticos)

* **Repositório de Contratos Corporativos:** Armazenamento centralizado de contratos com fornecedores, distribuidores, agentes de carga e transportadoras internacionais, com alertas automáticos de vencimento.
* **Gestão Regulatória e Sanitária Internacional (ANVISA e Órgãos Estrangeiros):**
  * Cadastro de dossiês, certificados de livre venda, notificações/registros na **ANVISA** (Brasil) e homologações sanitárias equivalentes por país de destino (ex: FDA, CPNP/União Europeia, INVIMA, etc.).
  * Vinculação de licenças sanitárias por linha de produto/cosmético e por país.
  * Alertas preventivos de expiração de registros sanitários e certificados de boas práticas.
  * Repositório de exigências legais/alfandegárias por país para consulta rápida da operação.

---

## 5. Requisitos Não-Funcionais

* **Segurança e Privacidade (LGPD):** Isolamento estrito de permissões para os módulos de RH (dados salariais/férias) e Jurídico.
* **Auditoria (Logs):** Registro histórico de alterações de estoque, aprovações de desconto, confirmações bancárias e atualizações de documentos regulatórios.
* **Internacionalização:** Suporte multi-moeda (USD, EUR, BRL) nas *Invoices* e formatação de endereços e documentos fiscais/aduaneiros internacionais (*Commercial Invoice*, *Packing List*).