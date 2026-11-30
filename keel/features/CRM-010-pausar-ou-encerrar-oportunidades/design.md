# Design - CRM-010

Gatilho: transições, metadados persistidos e regras server-side. Requisitos: `requirements.md`.

## Abordagem

Comandos distintos de pausa e encerramento. Serviço valida etapa/dados e salva metadados mais evento em transação; não permitir contornar regra por atualização genérica.

## Arquivos, contratos e dados

| Arquivo | Mudança | Limite |
| --- | --- | --- |
| `Data/CrmDbContext.cs`, `Migrations/` | Follow-up/motivo e constraints | Migration aditiva |
| `Opportunities/` | Comandos de estado | Regra no serviço |
| `wwwroot/index.html` | Formulários e estados | Erro próximo ao campo |
| `Renaissance.Api.Tests/` | Atomicidade, validação e reload | API e nova consulta |

## Alternativas e consequências

| Opção | Consequência | Decisão |
| --- | --- | --- |
| Comandos distintos | Regras explícitas | Proposta |
| Transição genérica | Pode ignorar metadata obrigatória | Rejeitada |

## Segurança, migração e observabilidade

Validar no servidor e impor constraints compatíveis. Estado e evento em transação; não apagar registro.
