# Design - CRM-008

Gatilho: nova entidade, FK, API e acesso. Requisitos: `requirements.md`.

## Abordagem

Persistir Opportunity no schema `comercial`, com cliente, vendedor, etapa, necessidade, país e timestamps. Migration aditiva; serviço validação server-side; quadro lê API após criar e recarregar.

## Arquivos, contratos e dados

| Arquivo | Mudança | Limite |
| --- | --- | --- |
| `src/Renaissance.Api/Data/CrmDbContext.cs`, `Migrations/` | Modelo, FK, checks e migration | Aditiva |
| `src/Renaissance.Api/Opportunities/`, `Program.cs` | Serviço, DTOs e rotas | Reusar policy VENDAS/auditoria |
| `src/Renaissance.Api/wwwroot/index.html` | Formulário e card inicial | API é fonte do estado |
| `src/Renaissance.Api.Tests/` | Persistência, HTTP, autorização | GET novo após POST |

## Alternativas e consequências

| Opção | Consequência | Decisão |
| --- | --- | --- |
| EF/PostgreSQL | Persistência durável; exige migration | Proposta |
| Estado local no navegador | Some ao recarregar | Rejeitada |

## Segurança, migração e observabilidade

Validar cliente/responsável ativo no servidor; salvar auditoria junto; comprovar reconsulta após reload. Banco real depende de PostgreSQL disponível.
