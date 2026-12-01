# CRM Renaissance — contexto do produto

Status: rascunho inicial, derivado dos documentos existentes; confirmar antes da primeira implementação.

## Visão

Plataforma web corporativa para centralizar vendas, financeiro, logística, RH, jurídico e visão executiva, conectando a captação da venda à entrega internacional. Fonte: `docs/Documento de Visão - CRM Renaissance.md`, seções 1, 4 e 5.

O primeiro cliente documentado é a Renaissance. O usuário pretende reutilizar o produto para a Prime Beauty, outro cliente do mesmo negócio, após a primeira implementação. Identidade visual, dados do emitente e diferenças operacionais devem ser configuráveis ou localizadas; a escolha entre instalações separadas e multiempresa ainda não foi feita. Fonte: usuário, 2026-11-23.

## Usuários e fluxo principal

Comercial, financeiro, logística, RH, jurídico, diretoria e administração têm perfis de acesso distintos. Um pedido segue da venda para conferência financeira antes da liberação logística. Fontes: `docs/Documento de Visão - CRM Renaissance.md`, seções 3 e 5; `docs/PRD Corporativo - CRM Renaissance.md`, seções 2 e 3.

## Fontes do projeto

| Documento | Uso |
| --- | --- |
| `docs/Documento de Visão - CRM Renaissance.md` | Objetivos, usuários e fluxo |
| `docs/PRD Corporativo - CRM Renaissance.md` | Requisitos funcionais e permissões |
| `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` | Entidades e integridade |
| `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md` | Navegação e telas |
| `docs/STACK Tecnologico - CRM Renaissance.md` | Stack proposto |

## Direção técnica proposta

O alvo é uma arquitetura de microsserviços organizados por domínio de negócio, com Vendas/Comercial, Logística e RH como serviços independentes. Cada serviço tem implantação e responsabilidade pelos próprios dados. Clientes, oportunidades, Kanban e propostas compõem a fronteira de Vendas/Comercial no MVP. A divisão dos demais domínios e os contratos entre serviços serão definidos nas histórias correspondentes. Fonte: direção informada pelo usuário em 2026-11-29; `docs/MVP Comercial - Escopo e Fluxo.md`, “Fluxo mínimo de ponta a ponta”.

O documento de stack descreve Next.js/TypeScript, .NET 8 e Python/FastAPI como proposta documental. Fonte: `docs/STACK Tecnologico - CRM Renaissance.md`, seções 1 e 2.

A base implementada utiliza ASP.NET Core .NET 10, PostgreSQL e interface estática. Consulte `README.md` para preparação e execução local. A proposta documental não representa integralmente a implementação atual.

## Princípios de engenharia

1. [review] Siga `AGENTS.md:L21` para separação da lógica de negócio e validação de permissões e mudanças de estado no servidor.
2. [review] Toda tarefa declara comportamento observável e comando de verificação real.
3. [review] Mudanças de modelo de dados, contrato ou dependência exigem decisão registrada no design da história.
4. [review] Siga `AGENTS.md:L22` para registrar resultados reais das verificações.
5. [review] Dados pessoais, financeiros e regulatórios exigem revisão específica de acesso e rastreabilidade.
6. [review] Dependências devem apontar para as regras de negócio; regras de domínio não devem depender de handlers HTTP ou componentes de interface.
7. [review] Abstrações e pontos de extensão precisam atender a um requisito atual; não introduza estrutura para necessidades hipotéticas.
8. [review] Valide entradas nas fronteiras e trate erros explicitamente, sem ocultar falhas com fallbacks silenciosos.

## Comandos de verificação

### Checks

- Fluxo documental: `node --test keel/tests/*.test.mjs`
- Build: `dotnet build Renaissance.Crm.sln --no-restore -m:1`
- Testes: `dotnet test Renaissance.Crm.sln --no-restore -m:1`

### Referências das verificações

- Consulte `keel/README.md`, seção “Começar”, e `README.md`, seção “Compilar e testar”.
- Lint, complexidade e arquitetura: comandos ainda não definidos.
- A existência de um comando não comprova sua execução; registre a evidência real.
