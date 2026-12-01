# Design - CRM-012

Gatilho: API de consulta, autorização e integração do quadro. Requisitos: `requirements.md`.

## Abordagem

Endpoint de pipeline com filtros opcionais e limite/paginação; aplicar acesso no servidor. Detalhe compõe oportunidade, cliente, metadata e timeline. UI consulta API ao abrir/recarregar.

## Arquivos, contratos e dados

| Arquivo | Mudança | Limite |
| --- | --- | --- |
| `src/Renaissance.Api/Opportunities/` | Query/filtros/detalhe | SQL parametrizado, policy antes de serializar |
| `src/Renaissance.Api/wwwroot/index.html` | Filtros, card, painel e estados vazio/erro | API é fonte oficial |
| `src/Renaissance.Api.Tests/` | Filtros, acesso, timeline e reload | Dados persistidos |

## Alternativas e consequências

| Opção | Consequência | Decisão |
| --- | --- | --- |
| Filtrar no servidor | Respeita acesso e escala | Proposta |
| Filtrar só cards carregados | Incompleto e bypass de escopo | Rejeitada |

## Segurança, migração e observabilidade

Sem schema novo previsto. Policy Sales mantém o pipeline compartilhado entre usuários ativos de VENDAS e master global. Validar clientId, país parcial sem distinção de caixa, datas UTC inclusivas por dia e etapa; período usa criação. Paginação padrão 50, máximo 100, rejeita valores fora da faixa. O detalhe compõe timeline tipada já persistida e não exibe valores/Invoice.
