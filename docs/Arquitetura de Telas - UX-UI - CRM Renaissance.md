# Especificação de UX/UI e Arquitetura de Telas — CRM Renaissance

**Versão:** 1.0

**Status:** Consolidado

**Empresa:** Renaissance (Cosméticos / Exportação)

## 1. Estrutura Global de Navegação (Shell do Sistema)

O sistema utiliza um layout corporativo responsivo com **Menu Lateral (Sidebar)** dinâmico (exibindo apenas os módulos permitidos pelo perfil RBAC do usuário) e **Barra Superior (Topbar)**.

* **Menu Lateral (Sidebar):**
  * 📊 **Dashboard Geral** *(Administrativo / Diretoria)*
  * 💼 **Vendas** *(Pipeline, Meus Reports, Clientes, Invoices)*
  * 📦 **Logística** *(Estoque/Cubagem, Cotações de Prazo, Expedição Internacional)*
  * 💰 **Financeiro** *(Fila de Liberação, Conciliação/SWIFT)*
  * 👥 **Recursos Humanos** *(Colaboradores CLT/PJ, Férias)*
  * ⚖️ **Jurídico & Regulatório** *(Contratos, Registros ANVISA/Internacionais)*

* **Barra Superior (Topbar):**
  * Busca Global (por Código de *Invoice*, Cliente, SKU ou Rastreio AWB/BL).
  * Central de Notificações em tempo real (liberação financeira, resposta de prazo logístico, ocorrência aduaneira, vencimento de registro sanitário/contrato).
  * Perfil do Usuário e Logout.

---

## 2. Wireframes Textuais e Fluxo das Telas

### Tela 1: Painel Comercial & Pipeline de Vendas (Módulo Vendas)

#### 1.1 Cabeçalho do Painel do Vendedor (Ações Rápidas e Reports)
* **Filtros:** Busca por cliente, país, período e status.
* **Botões de Ação Primária:**
  * `[+ Novo Lead / Oportunidade]`
  * **`[Gerar Report Diário]`:** Consolida automaticamente todos os contatos realizados, feedbacks registrados e movimentações de cards do vendedor no dia atual (com opção de exportar PDF/Excel via serviço Python ou copiar resumo).
  * **`[Gerar Report Semanal]`:** Consolida o desempenho da semana (novos leads prospectados, conversas avançadas, propostas/rascunhos de *Invoice* gerados, negócios fechados, contatos pausados/encerrados e histórico de feedbacks).

#### 1.2 Quadro Kanban (Pipeline)
* **Colunas Ativas:** `Prospecção` $\rightarrow$ `Abordagem` $\rightarrow$ `Conversa` $\rightarrow$ `Proposta Enviada` $\rightarrow$ `Negociação` $\rightarrow$ `Fechado / Ganho`.
* **Áreas de Saída:** `Contato Pausado` (exige *Data de Follow-up*) e `Contato Encerrado` (exige *Motivo de Perda*).
* **Informações Visíveis no Card:** Nome da Empresa, País (com bandeira), Valor Estimado (USD/EUR), Data do Último Contato e Indicador de Rascunho de *Invoice*.

#### 1.3 Gaveta / Modal de Detalhes do Card (Timeline de Feedbacks)
Ao clicar em qualquer card da pipeline, abre-se o painel detalhado dividido em duas áreas:
* **Área Esquerda (Dados & Ações):** Dados do contato, etapa atual, botões `[Pausar Contato]`, `[Encerrar Contato]` e `[Abrir Rascunho de Invoice]` (habilitado a partir de *Negociação*).
* **Área Direita (Log de Interações / Feedback do Vendedor):**
  * Campo de texto rico + seletor de canal (`E-mail`, `Ligação`, `WhatsApp`, `LinkedIn`, `Reunião`) + botão `[Registrar Feedback]`.
  * **Timeline Cronológica Imutável:** Histórico de todos os feedbacks escritos pelo vendedor, mudanças de etapa e datas/horários exatos de cada tentativa de abordagem — alimentando diretamente os relatórios diário e semanal.

---

### Tela 2: Construtor de Rascunho e Emissão de Invoice (Módulo Vendas)

* **Cabeçalho da Operação:**
  * **Emissor:** Dados fixos da **Renaissance** (Razão Social, CNPJ, Endereço de Exportação).
  * **Destinatário:** Seleção do Cliente + Endereço de Entrega Internacional.
  * **Logística & Condições:** Moeda (`USD`/`EUR`/`BRL`), Incoterm (`FOB`, `CIF`, `EXW`, `DDP`), Modal (`Aéreo`, `Marítimo`, `Rodoviário`, `Courier`) e Transportadora Externa.

* **Grade de Produtos (Cálculo Automático):**
  * Seleção de Cosméticos (SKU) + Quantidade.
  * **Colunas calculadas automaticamente:**
    * *Status Estoque:* Tag verde (`Em Estoque — Prazo Padrão: X dias`) ou Tag amarela (`Sem Estoque — Requer Prazo Logística`).
    * *Cubagem & Peso:* Número estimado de caixas, dimensões e peso bruto total ($kg$ e $m^3$).
    * *Validação Sanitária (Cruzamento Jurídico):* Semáforo verde (`Registro ANVISA/País Válido`) ou alerta amarelo/vermelho (`Registro Vencido ou Ausente no país de destino`).

* **Rodapé & Travas de Emissão:**
  * Resumo financeiro (Subtotal Produtos + Frete + Desconto % = Valor Total).
  * **Botões:** `[Salvar Rascunho]`, `[Solicitar Prazo à Logística]` *(se houver item sem estoque)*, `[Solicitar Aprovação de Desconto]` *(se desconto > padrão)* e **`[Gerar Invoice Final]`** *(desbloqueado após aprovações; gera PDF oficial via Python e envia ao Financeiro)*.

---

### Tela 3: Fila de Liberação Bancária (Módulo Financeiro)

* **Visão Principal:** Tabela filtrável por status (`Aguardando Pagamento`, `Pagamento Confirmado`).
* **Colunas:** Código da *Invoice*, Cliente/País, Valor Total + Moeda, Data de Emissão, Dias em Aberto.
* **Modal de Confirmação (Gatilho de Trava):**
  * Campos: Valor Recebido, Taxa de Câmbio aplicada, Conta Bancária de Destino, Data da Compensação e Upload do Comprovante/SWIFT.
  * **Ação Principal:** Botão verde **`Confirmar Pagamento e Liberar para Logística`** (envia o pedido imediatamente para a fila do galpão).

---

### Tela 4: Painel Operacional Internacional (Módulo Logística)

Dividido em **3 Abas**:
1. **Aba 1 — Expedição (Pedidos Liberados):**
   * Quadro/Lista com os status: `Aguardando Separação` $\rightarrow$ `Em Separação` $\rightarrow$ `Expedido / Em Trânsito` $\rightarrow$ `Entregue` (com destaque vermelho para **`Ocorrência / Problema na Entrega`**).
   * **Modal de Expedição:** Exige Código de Rastreio (*AWB* / *BL*), confirmação da Transportadora Externa e anexo do *Packing List*.
   * **Modal de Ocorrência Internacional:** Tipo de incidente (Retenção Aduaneira, Atraso de Embarque, Documentação, Avaria), Descrição e Plano de Ação (gera alerta imediato no Dashboard Administrativo).
2. **Aba 2 — Cotações de Prazo (Solicitações de Vendas):**
   * Fila exclusiva de rascunhos de *Invoice* contendo itens sem estoque para preenchimento de prazo de reposição/entrega e valor de frete.
3. **Aba 3 — Estoque, Cubagem & Prazos Padronizados:**
   * Tabela de SKUs (saldo físico, saldo reservado, dimensões da caixa, unidades por caixa, peso bruto) e tabela de prazos padrão por País/Modal.

---

### Tela 5: Gestão de Pessoas & Férias (Módulo RH)

* **Aba 1 — Colaboradores & Prestadores (CLT / PJ):** Tabela com filtros por vínculo, cargo, vigência de contrato e acesso seguro aos documentos anexos.
* **Aba 2 — Controle de Férias:**
  * Indicadores de período aquisitivo e saldo de dias por colaborador.
  * Fila de solicitações pendentes com botões `[Aprovar]` / `[Recusar]` e calendário mensal visual de ausências programadas.

---

### Tela 6: Contratos & Conformidade Sanitária (Módulo Jurídico)

* **Aba 1 — Contratos Corporativos:** Listagem de contratos (Clientes, Fornecedores, Transportadoras) com semáforo de vencimento (30/60 dias) e download seguro de PDF.
* **Aba 2 — Registros Sanitários (ANVISA & Órgãos Estrangeiros):** Matriz Produto $\times$ País de Destino mostrando órgão regulador, número do registro, data de validade e status (`Válido`, `Em Renovação`, `Vencido`).

---

### Tela 7: Dashboard Executivo (Módulo Administrativo)

* **Cards de KPI no Topo:** Faturamento Confirmado (Mês), *Invoices* Aguardando Pagamento, Cargas em Trânsito Internacional e Alertas Críticos Ativos.
* **Painéis Centrais:**
  * Funil de Vendas (taxa de conversão por etapa + acesso rápido aos reports consolidados da equipe comercial).
  * **Central de Pendências / Aprovações Rápidas:** Descontos comerciais aguardando aval do Administrativo, Ocorrências Aduaneiras abertas e Contratos/Registros Sanitários próximos do vencimento.