# Design - CRM-011

Gatilho: entidade persistente, contrato e imutabilidade. Requisitos: `requirements.md`.

## Abordagem

Persistir interação com canal, texto simples, autor/timestamp do servidor e FK. Endpoint apenas insere; timeline compõe interações e eventos de etapa, ordenados por timestamp/ID.

## Arquivos, contratos e dados

| Arquivo | Mudança | Limite |
| --- | --- | --- |
| `Data/CrmDbContext.cs`, `Migrations/` | Interação append-only e índices | FK oportunidade/usuário |
| `Opportunities/` | API de inserção/leitura da timeline | Autor da sessão |
| `wwwroot/index.html` | Canal, feedback e timeline | Escapar texto |
| `Renaissance.Api.Tests/` | Autoria, canal, imutabilidade e reload | Nova leitura API |

## Alternativas e consequências

| Opção | Consequência | Decisão |
| --- | --- | --- |
| Eventos tipados + timeline composta | Regras claras, composição extra | Proposta |
| Log JSON genérico | Flexível, consultas frágeis | Não recomendado |

## Segurança, migração e observabilidade

Policy VENDAS, append-only no serviço/DbContext, escapar conteúdo. Texto simples obrigatório, aparado nas extremidades e limitado a 4.000 caracteres, alinhado ao limite já usado pelos feedbacks de pausa/encerramento e ao tipo persistido no MVP.
