# Design - CRM-009

Gatilho: mudança de dados/contrato e autorização. Requisitos: `requirements.md`.

## Abordagem

Serviço valida transição; grava etapa e evento append-only na mesma transação. UI atualiza card somente após sucesso e reconsulta API após reload.

## Arquivos, contratos e dados

| Arquivo | Mudança | Limite |
| --- | --- | --- |
| `Data/CrmDbContext.cs`, `Migrations/` | Eventos de etapa e índices | Append-only |
| `Opportunities/` | Serviço/endpoint de transição | Regra no serviço |
| `wwwroot/index.html` | Mover card e atualizar quadro | Estado somente da API |
| `Renaissance.Api.Tests/` | Transições, autorização e recarga | Nova consulta após mover |

## Alternativas e consequências

| Opção | Consequência | Decisão |
| --- | --- | --- |
| Evento dedicado | Histórico e reports claros; tabela nova | Proposta |
| Atualizar só etapa atual | Sem trilha histórica | Rejeitada |

## Segurança, migração e observabilidade

Policy VENDAS no servidor; evento e estado atômicos; impedir update/delete de evento.
