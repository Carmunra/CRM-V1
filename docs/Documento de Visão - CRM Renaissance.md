# Documento de Visão: CRM Renaissance

**Versão:** 1.0

**Status:** Rascunho Inicial

**Empresa:** Renaissance

## 1. Introdução

### 1.1 Propósito

Este documento tem como objetivo definir a visão de alto nível, o escopo funcional e as necessidades de negócio para o desenvolvimento do **CRM Renaissance**. O sistema visa centralizar as operações comerciais, operacionais e administrativas da empresa em uma única plataforma integrada.

### 1.2 Escopo do Projeto

O CRM Renaissance será uma plataforma web corporativa desenhada para conectar o fluxo operacional ponta a ponta (desde a captação da venda até a entrega logística, passando pela validação financeira) e gerenciar processos internos de apoio (Recursos Humanos, Jurídico e Gestão Executiva).

## 2. Posicionamento e Oportunidade de Negócio

### 2.1 Declaração do Problema

Atualmente, a gestão de informações entre vendas, financeiro, logística e áreas administrativas demanda sincronização constante para evitar falhas operacionais (como envios sem confirmação de pagamento) e perda de visibilidade gerencial sobre contratos e indicadores.

### 2.2 Oportunidade de Solução

Unificar os departamentos em um ecossistema único onde:

* A transição entre áreas ocorra por meio de gatilhos automatizados e auditáveis.

* Os dados sensíveis de cada departamento sejam protegidos por níveis de acesso granulares.

* A diretoria tenha visibilidade em tempo real da saúde operacional e financeira da Renaissance.

## 3. Stakeholders e Perfis de Usuários

| Perfil | Departamento | Responsabilidade Principal no Sistema | 
| ----- | ----- | ----- | 
| **Vendedor / Comercial** | Vendas | Gestão de leads, movimentação da pipeline e geração de pedidos. | 
| **Analista Financeiro** | Financeiro | Conferência de pagamentos e liberação de pedidos para expedição. | 
| **Operador / Gestor Logístico** | Logística | Gestão de estoque no galpão, separação, expedição e rastreio de entrega. | 
| **Analista de RH** | Recursos Humanos | Gestão de contratos de colaboradores e prestadores, controle de férias. | 
| **Analista / Advogado** | Jurídico | Gestão de contratos corporativos, transportadoras e fornecedores. | 
| **Diretoria / Gestor Geral** | Administrativo | Acompanhamento de KPIs consolidados via Dashboard Geral. | 
| **Administrador do Sistema** | TI / Operações | Gestão de usuários, permissões (RBAC) e configurações globais. | 

## 4. Visão Geral dos Módulos (Escopo Funcional)

### 4.1 Módulo de Vendas (Comercial)

* **Pipeline de Vendas:** Visualização em formato Kanban das etapas do funil comercial.

* **Gestão de Clientes e Leads:** Cadastro completo de clientes (PF/PJ), histórico de interações e propostas.

* **Geração de Pedidos:** Conversão de oportunidades ganhas em pedidos formais, enviando automaticamente a demanda para validação financeira.

### 4.2 Módulo Financeiro

* **Contas a Receber (Pedidos):** Recebimento da fila de pedidos fechados pelo time comercial.

* **Validação e Liberação:** Conciliação do pagamento e acionamento da trava/gatilho de **Liberação para Logística**.

* **Histórico Financeiro:** Registro de comprovantes, status de pagamento e pendências por cliente.

### 4.3 Módulo de Logística

* **Fila de Expedição:** Visualização exclusiva de pedidos devidamente liberados pelo departamento Financeiro.

* **Gestão de Galpão:** Controle de entrada/saída de mercadorias, separação e embalagem (picking & packing).

* **Rastreamento de Entrega:** Acompanhamento do status do transporte desde a saída do galpão até a confirmação de entrega ao cliente final.

### 4.4 Módulo Administrativo (Dashboard Geral)

* **Visão Executiva:** Painel consolidado com indicadores-chave de desempenho (KPIs) de todos os setores.

* **Métricas Principais:** Volume de vendas, taxa de conversão, pedidos aguardando liberação financeira, status das entregas, quadro de colaboradores e alertas de contratos.

### 4.5 Módulo de Recursos Humanos (RH)

* **Gestão de Pessoas:** Cadastro unificado de funcionários (CLT) e prestadores de serviços (PJ).

* **Contratos de Trabalho e Prestação:** Armazenamento digital, controle de vigência e histórico contratual.

* **Gestão de Férias:** Controle de períodos aquisitivos, agendamento, aprovações e calendário de ausências.

### 4.6 Módulo Jurídico

* **Repositório de Contratos:** Gestão centralizada de contratos comerciais com empresas clientes, contratos de transporte/frete e fornecedores.

* **Controle de Prazos e Renovações:** Alertas automáticos para vencimento, reajuste ou renovação contratual.

* **Status Jurídico:** Fluxo de aprovação de minutas e anexação de documentos assinados.

## 5. Fluxo Operacional Integrado (Core Business)

O fluxo principal do sistema seguirá a seguinte sequência obrigatória:

1. **Vendas** fecha o negócio na pipeline e gera o **Pedido**.

2. O pedido entra no status *Aguardando Pagamento* e é notificado ao **Financeiro**.

3. O **Financeiro** confirma o recebimento do valor e altera o status para *Liberado para Logística*.

4. A **Logística** recebe a ordem de separação no galpão, realiza a expedição e atualiza o status até a *Entrega Concluída*.

5. Todos os eventos alimentam em tempo real os indicadores do **Dashboard Administrativo**.

## 6. Requisitos Não-Funcionais (Diretrizes Técnicas)

* **Segurança e Controle de Acesso (RBAC):** Isolamento rigoroso entre módulos. Usuários operacionais não devem visualizar dados confidenciais de RH ou Jurídico.

* **Auditoria e Logs:** Registro de histórico (quem alterou, o que alterou e quando), especialmente nas liberações financeiras e alterações contratuais.

* **Disponibilidade e Responsividade:** Acesso via navegador web (desktop e dispositivos móveis/tablets para operação no galpão).

* **Escalabilidade:** Arquitetura preparada para futuras integrações (emissão de NF-e, gateways de pagamento, APIs de rastreio de transportadoras).

## 7. Próximos Passos

1. Validação deste Documento de Visão com os líderes de cada departamento da Renaissance.

2. Levantamento detalhado das regras de negócio por módulo (**BRD / Especificação Funcional**).

3. Desenho do modelo de dados (**DER**) e definição da arquitetura tecnológica.

4. Prototipação das telas principais (Wireframes).