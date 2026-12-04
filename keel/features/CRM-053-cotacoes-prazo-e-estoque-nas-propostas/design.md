# Design — CRM-053

Gatilho: nova tabela `logistica.cotacoes_prazo` com migração EF Core, novos endpoints de integração entre Vendas e Logística e regra de bloqueio condicional em `ProposalService.IssueVersionAsync`.
Requisitos: `requirements.md`

## Abordagem

Mantemos o isolamento modular dentro de `Renaissance.Api`: a nova entidade `LogisticsQuoteRequest` e toda a lógica de avaliação logística e fila de cotações vivem em `src/Renaissance.Api/Logistics/` (`LogisticsQuoteService.cs` + rotas em `LogisticsEndpoints.cs`), enquanto `ProposalService.IssueVersionAsync` consulta apenas se há uma cotação `Pending` na revisão atual da proposta.

### Modelo de dados (`logistica.cotacoes_prazo`)
- `LogisticsQuoteStatus`: `Pending`, `Answered`, `Cancelled`
- `LogisticsQuoteTriggerReason`: `OutOfStock`, `SpecialFreight`, `Both`
- Entidade `LogisticsQuoteRequest` mapeada para `logistica.cotacoes_prazo`:
  - `id` (uuid PK)
  - `proposta_id` (uuid FK para `comercial.propostas`, Restrict)
  - `proposta_revisao` (int)
  - `oportunidade_id` (uuid FK para `comercial.oportunidades`, Restrict)
  - `cliente_id` (uuid FK para `comercial.clientes`, Restrict)
  - `solicitado_por_id` (uuid FK para `core.usuarios`, Restrict)
  - `pais_destino` (varchar 2, ISO-2)
  - `modal` (varchar 20: `Air`, `Sea`, `Road`, `Courier`)
  - `motivo_gatilho` (varchar 30: `OutOfStock`, `SpecialFreight`, `Both`)
  - `observacoes_vendedor` (varchar 1000, nullable)
  - `itens_snapshot_json` (jsonb — lista de `QuoteItemSnapshot`: `CatalogProductId`, `ProductName`, `Sku`, `Quantity`, `AvailableQuantity`, `ShortfallQuantity`, `EstimatedBoxes`, `TotalVolumeM3`, `TotalGrossWeightKg`)
  - `status` (varchar 20: `Pending`, `Answered`, `Cancelled`)
  - `prazo_estimado_dias` (int, nullable, check positivo)
  - `frete_estimado_usd` (numeric 18,2, nullable, check não negativo)
  - `observacoes_logistica` (varchar 1000, nullable)
  - `respondido_por_id` (uuid FK para `core.usuarios`, nullable, Restrict)
  - `respondido_em` (timestamptz, nullable)
  - `criado_em`, `atualizado_em`
  - Índice único filtrado em PostgreSQL: `proposta_id WHERE status = 'Pending'` (`ux_cotacoes_prazo_proposta_pendente`), além de checagem no serviço para compatibilidade com EF Core InMemory.

### Contratos de API (HTTP)
1. **Lado Comercial (policy `Sales` + checagem de titularidade da proposta via `CanViewAllCommercialData`)**:
   - `GET /api/proposals/{id:guid}/logistics-assessment?country=XX&modal=Air`: retorna `ProposalLogisticsAssessmentView` (itens avaliados com estoque/cubagem, totais de caixas/$m^3$/$kg$, prazo padrão encontrado se houver, `needsLogisticsQuote`, `hasOutOfStockItems`, `latestQuote` com `isStale`).
   - `GET /api/proposals/{id:guid}/logistics-quotes`: lista histórico de cotações vinculadas à proposta.
   - `POST /api/proposals/{id:guid}/logistics-quotes`: abre nova cotação (`destinationCountry`, `modal`, `specialFreight`, `notes`). Valida gatilho condicional (`OutOfStock` ou `specialFreight == true`) e unicidade de `Pending`.
   - `POST /api/proposals/{id:guid}/logistics-quotes/{quoteId:guid}/cancel`: cancela uma cotação `Pending` da proposta.
2. **Lado Logística (policy `Logistics` — `LOGISTICA` e `Master global`)**:
   - `GET /api/logistics/quotes?status=Pending`: lista a fila de cotações (filtrável por `status`), retornando cliente, país, modal, motivo, itens/déficits/cubagem, vendedor solicitante, revisão e status, sem preços unitários ou totais da proposta.
   - `POST /api/logistics/quotes/{quoteId:guid}/respond`: responde com `estimatedLeadTimeDays` (1..365), `estimatedFreightUsd` (opcional, não negativo, até 2 casas) e `notes` (opcional, até 1000 chars).
3. **Integração na emissão (`ProposalService.IssueVersionAsync`)**:
   - Verifica `await db.LogisticsQuoteRequests.AsNoTracking().AnyAsync(q => q.ProposalId == proposal.Id && q.Status == LogisticsQuoteStatus.Pending && q.ProposalRevision == proposal.Revision, cancellationToken)`. Se `true`, lança `ProposalValidationException` (`400 Bad Request`).

## Arquivos, contratos e dados

| Arquivo | Mudança | Reuso ou limite |
| --- | --- | --- |
| `src/Renaissance.Api/Logistics/LogisticsEntities.cs` | Adicionar `LogisticsQuoteRequest`, `LogisticsQuoteStatus`, `LogisticsQuoteTriggerReason` | Mantém entidades da CRM-052 intactas |
| `src/Renaissance.Api/Logistics/LogisticsQuoteService.cs` | Avaliação logística da proposta + criação, cancelamento, listagem e resposta de cotações | Reutiliza `CubageCalculator` e consultas de `WarehouseStockLots` / `StandardLeadTimes` |
| `src/Renaissance.Api/Logistics/LogisticsEndpoints.cs` | Mapear `/api/proposals/{id}/logistics-assessment`, `/api/proposals/{id}/logistics-quotes*` e `/api/logistics/quotes*` | Handlers finos com policies `Sales` e `Logistics` |
| `src/Renaissance.Api/Proposals/ProposalService.cs` | Bloquear emissão em `IssueVersionAsync` quando houver cotação `Pending` na revisão atual | Zero impacto em propostas sem cotação pendente |
| `src/Renaissance.Api/Data/CrmDbContext.cs` | Mapear `logistica.cotacoes_prazo` com constraints e índice único filtrado | Segue convenções de nomes em português |
| `src/Renaissance.Api/Migrations/*_AddLogisticsQuotes.cs` | Migração EF Core reproduzível | Gerada via `dotnet ef migrations add` |
| `src/Renaissance.Api/Program.cs` | Registrar `LogisticsQuoteService` | Injeção de dependência padrão |
| `src/Renaissance.Api/wwwroot/index.html` | Painel logístico no modal de propostas + subaba **Cotações de Prazo** e modal de resposta na Logística | Sem alterar o restante das telas comerciais |
| `src/Renaissance.Api.Tests/LogisticsQuoteApiTests.cs` | Testes de integração para avaliação logística, gatilho condicional, fila/resposta RBAC, bloqueio de emissão e `isStale` | Padrão `WebApplicationFactory` + EF Core InMemory |

## Alternativas e consequências

| Opção | Vantagem | Custo ou risco | Decisão |
| --- | --- | --- | --- |
| Bloquear emissão de qualquer proposta que tenha item sem estoque mesmo sem abrir cotação | Aderência estrita ao texto da RN-V01 para Invoice Final | Quebraria o MVP comercial onde produtos podem ainda não ter lotes lançados | Rejeitada nesta fase; bloqueio exige cotação `Pending` aberta |
| Congelar snapshot dos itens/déficits/cubagem na `LogisticsQuoteRequest` (JSONB) | Logística vê exatamente o que foi cotado mesmo se o vendedor alterar o rascunho depois; protege sigilo de preços | Pequena duplicação de snapshot no momento da abertura | Aceita |

## Segurança, migração e observabilidade

- **Segurança:** endpoints do lado Comercial exigem policy `Sales` e verificam titularidade da carteira (`CanViewAllCommercialData` ou dono da proposta); endpoints da fila de cotações exigem policy `Logistics` e nunca retornam preços unitários, descontos ou total financeiro da proposta.
- **Migração:** apenas adiciona a nova tabela `logistica.cotacoes_prazo` sem alterar tabelas existentes; verificada com `has-pending-model-changes` e `migrations script --idempotent`.
- **Observabilidade:** criação, cancelamento e resposta de cotação geram entradas em `core.logs_auditoria` (`entidade = "cotacao_prazo"`).
