# Arquitetura do Stack Tecnológico — CRM Renaissance

**Versão:** 1.1 (Atualizada com Reports Comerciais em Python)  
**Status:** Consolidado para Desenvolvimento  
**Empresa:** Renaissance (Cosméticos / Exportação)  

**Direção atual (2026-11-29).** Vendas/Comercial, Logística e RH são fronteiras de microsserviços independentes, conforme decisão do usuário registrada em `keel/product.md`, seção “Direção técnica proposta”. As seções abaixo descrevem a proposta original de monólito modular com serviço satélite. A divisão dos demais domínios, os contratos e o plano de implantação por serviço ainda serão detalhados.

---

## 1. Visão Geral da Arquitetura

O ecossistema do **CRM Renaissance** adota o padrão **Modular Monolith + Serviço Satélite**, combinando a segurança transacional e tipagem forte do **C# (.NET 8)** para o núcleo operacional/financeiro com a agilidade e o ecossistema documental/analítico do **Python 3.12** para automações, geração de PDFs internacionais, relatórios comerciais e alertas regulatórios.

```text
                         ┌─────────────────────────────────────┐
                         │       FRONT-END (Web / Mobile)      │
                         │    React / Next.js (TypeScript)     │
                         └──────────────────┬──────────────────┘
                                            │ HTTPS / REST + JWT
                                            ▼
┌───────────────────────────────────────────────────────────────────────────────────────┐
│                                 API GATEWAY / REVERSE PROXY                           │
└───────────────────┬───────────────────────────────────────────────┬───────────────────┘
                    │                                               │
                    ▼                                               ▼
┌───────────────────────────────────────┐       ┌───────────────────────────────────────┐
│       CORE BACK-END (C# / .NET 8)     │       │   SERVIÇO SATÉLITE (Python / FastAPI) │
│          (Modular Monolith)           │       │      (Documentos, Jobs & BI)          │
│                                       │       │                                       │
│ • Auth & RBAC (Policies)              │       │ • Geração de PDFs (Commercial Invoice,│
│ • Módulo Vendas, Pipeline & Feedbacks │       │   Packing List e Etiquetas)           │
│ • Módulo Estoque & Cubagem            │       │ • Reports Comerciais (Diário/Semanal) │
│ • Módulo Financeiro (Trava ACID)      │       │ • Workers Agendados (Alertas ANVISA,  │
│ • Módulo Logística Internacional      │       │   Vencimento Contratos e Férias RH)   │
│ • Módulo Jurídico & RH                │       │ • Exportação Excel / Relatórios BI    │
└───────────────────┬───────────────────┘       └───────────────────┬───────────────────┘
                    │                                               │
                    │        ┌─────────────────────────────┐        │
                    └───────►│   MENSAGERIA / CACHE        │◄───────┘
                             │   Redis / RabbitMQ          │
                             └──────────────┬──────────────┘
                                            │
                    ┌───────────────────────┴───────────────────────┐
                    ▼                                               ▼
┌───────────────────────────────────────┐       ┌───────────────────────────────────────┐
│      BANCO DE DADOS RELACIONAL        │       │         OBJECT STORAGE (S3/R2)        │
│            PostgreSQL 16              │       │                                       │
│                                       │       │ • Contratos Jurídicos e RH (PDF)      │
│ • Schemas isolados por domínio        │       │ • Comprovantes SWIFT / POD            │
│ • Integridade transacional (ACID)     │       │ • Dossiês Sanitários (ANVISA / FDA)   │
└───────────────────────────────────────┘       └───────────────────────────────────────┘
```

---

## 2. Camadas da Aplicação

### 2.1 Camada de Apresentação (Front-end)
* **Framework Principal:** **Next.js (React) com TypeScript** *(Alternativa 100% Microsoft: Blazor WebAssembly / Server)*.
* **Estilização & UI:** **Tailwind CSS + shadcn/ui** — Componentes corporativos para quadros Kanban (Pipeline Comercial com gaveta de timeline/feedbacks), tabelas de estoque/cubagem, calendários visuais (Férias RH) e dashboards executivos.
* **Gerenciamento de Estado e Formulários:** **TanStack Query (React Query)** para cache de requisições + **React Hook Form + Zod** para validação rigorosa de dados (dimensões de caixas, Tax ID/CNPJ, moedas estrangeiras).

### 2.2 Núcleo Transacional (Back-end Principal — C#)
* **Linguagem & Runtime:** **C# 12 / .NET 8 (ASP.NET Core Web API)**.
* **Estilo Arquitetural:** **Modular Monolith** estruturado com **Clean Architecture** e **CQRS** (via MediatR), dividindo a aplicação em domínios desacoplados:
  * `Renaissance.Modules.Vendas` (inclui registro imutável de logs/feedbacks por oportunidade)
  * `Renaissance.Modules.Financeiro`
  * `Renaissance.Modules.Logistica`
  * `Renaissance.Modules.Juridico`
  * `Renaissance.Modules.RH`
  * `Renaissance.Modules.Admin`
* **Acesso a Dados:**
  * **Entity Framework Core (EF Core):** Comandos de escrita, regras de domínio e transações atômicas (ex: confirmação de pagamento liberando ordem logística).
  * **Dapper:** Consultas de leitura ultrarrápidas para o Dashboard Administrativo e relatórios operacionais.
* **Segurança & RBAC:** Autenticação via **JWT (JSON Web Tokens)** com **Authorization Policies** baseadas em departamento/perfil e criptografia de dados sensíveis (salários/contratos).

### 2.3 Serviço Satélite de Documentos e Automação (Back-end Auxiliar — Python)
* **Linguagem & Framework:** **Python 3.12 + FastAPI**.
* **Processamento Assíncrono & Agendamento:** **Celery + Redis** (ou **APScheduler**).
* **Responsabilidades Específicas:**
  1. **Motor Documental Internacional:** Geração de PDFs padronizados de comércio exterior (*Commercial Invoice*, *Packing List* com cálculo de cubagem em $m^3$ e etiquetas de expedição) utilizando **WeasyPrint** (HTML/CSS para PDF) ou **ReportLab**.
  2. **Gerador de Reports Comerciais (Diário e Semanal):** Endpoint dedicado acionado pelo painel do vendedor para compilar os logs de feedback (`oportunidade_interacoes`) e movimentações da pipeline em relatórios formatados em PDF e Excel (`.xlsx`) via **Pandas** e **WeasyPrint**.
  3. **Robô de Alertas Preventivos (Cron Jobs):** Varredura diária para disparar notificações de:
     * Expiração de registros sanitários (**ANVISA**, FDA, CPNP, etc.);
     * Vencimento de contratos jurídicos (transportadoras, distribuidores, fornecedores);
     * Vencimento de períodos aquisitivos de férias no RH.
  4. **Exportação Analítica Executiva:** Geração de planilhas gerenciais multi-abas (`.xlsx`) usando **Pandas** e **OpenPyXL**.

---

## 3. Persistência, Mensageria e Infraestrutura

### 3.1 Banco de Dados Relacional
* **SGBD:** **PostgreSQL 16**.
* **Estratégia de Organização:** Uso de **Schemas Lógicos** (`vendas`, `financeiro`, `logistica`, `juridico`, `rh`, `core`) dentro da mesma instância para manter fronteiras claras entre os módulos e facilitar futuras extrações de microsserviços, se necessário.

### 3.2 Comunicação Entre C# e Python (Mensageria)
* **Broker:** **Redis (Streams/PubSub)** ou **RabbitMQ**.
* **Fluxo de Eventos:**
  * Quando a API **C#** conclui a emissão de uma *Invoice*, ela publica o evento `InvoiceEmitidaEvent` na fila.
  * O worker **Python** consome o evento, renderiza os PDFs da *Commercial Invoice* e do *Packing List*, salva no Object Storage e atualiza os links na base.
  * Para geração sob demanda de **Report Diário/Semanal** pelo vendedor, o Front-end ou API C# consulta o endpoint síncrono/assíncrono do **FastAPI (Python)** retornando o arquivo pronto para download.

### 3.3 Armazenamento de Arquivos (Object Storage)
* **Provedor:** **AWS S3** ou **Cloudflare R2**.
* **Segurança de Acesso:** Bucket 100% privado. O back-end **C#** valida se o usuário tem permissão departamental (ex: perfil `JURIDICO` ou `RH`) e gera uma **Presigned URL** temporária (válida por 5 minutos) para visualização ou download seguro.

### 3.4 DevOps, Deploy e Observabilidade
* **Containerização:** **Docker** e **Docker Compose** (orquestrando containers separados para Front-end, API .NET, API/Worker Python, PostgreSQL e Redis).
* **CI/CD:** **GitHub Actions** (build, execução de testes unitários xUnit/Pytest e deploy automatizado).
* **Logs e Monitoramento:** **Serilog** (no .NET) + **Loguru** (no Python) centralizados via **Seq** ou **Grafana Loki** para rastreabilidade completa de auditoria.

---

## 4. Resumo da Divisão de Responsabilidades

| Camada / Domínio | Tecnologia Escolhida | Motivo da Escolha |
| :--- | :--- | :--- |
| **Front-end Web** | Next.js (React + TypeScript) + Tailwind | Produtividade em interfaces complexas (Kanban com timeline de feedbacks, Dashboards, Calendários). |
| **Core API & Regras Críticas** | **C# (.NET 8 + EF Core)** | Segurança transacional, tipagem forte para cálculos financeiros/cubagem e RBAC rigoroso. |
| **PDFs, Reports & Jobs** | **Python 3.12 (FastAPI + Pandas/WeasyPrint)** | Melhor ecossistema para geração de PDFs internacionais, Reports Diários/Semanais de Vendas e rotinas agendadas. |
| **Banco de Dados** | **PostgreSQL 16** | Robustez relacional (ACID) aliada a colunas `JSONB` para snapshots e metadados regulatórios. |
| **Fila & Cache** | **Redis** | Comunicação assíncrona leve entre C# e Python + cache de sessões. |
| **Storage de Documentos** | **AWS S3 / Cloudflare R2** | Armazenamento escalável e seguro para contratos, SWIFT e certificados ANVISA. |
