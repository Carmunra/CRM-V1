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

O documento de stack descreve Next.js/TypeScript no front-end, .NET 8 para o núcleo transacional e Python/FastAPI para documentos e automações. Isto é uma proposta documental; este diretório ainda não contém a aplicação. Fonte: `docs/STACK Tecnologico - CRM Renaissance.md`, seções 1 e 2.

## Princípios de engenharia

1. Regras de negócio e autorização ficam no servidor, com testes para mudanças de estado.
2. Toda tarefa declara o comportamento observável e um comando de verificação real.
3. Mudança de modelo de dados, contrato ou dependência requer decisão registrada no design da história.
4. Evidência de teste não executado é `não disponível`, nunca `passou`.
5. Dados pessoais, financeiros e regulatórios exigem revisão específica de acesso e rastreabilidade.

## Comandos de verificação

Fluxo documental: `node --test keel/tests/*.test.mjs`. Testes, lint e build da aplicação: não disponíveis até a criação do código.
