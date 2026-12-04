# Tarefas — CRM-053

Requisitos: `requirements.md` · Design: `design.md`
Status: rascunho

## T1 — Modelo de dados `logistica.cotacoes_prazo`, migração e avaliação logística de propostas

Covers: R1 / AC-1.1, AC-1.2, AC-1.3
Files: `src/Renaissance.Api/Logistics/LogisticsEntities.cs`, `src/Renaissance.Api/Logistics/LogisticsQuoteService.cs`, `src/Renaissance.Api/Logistics/LogisticsEndpoints.cs`, `src/Renaissance.Api/Data/CrmDbContext.cs`, `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api/Migrations/*`, `src/Renaissance.Api.Tests/LogisticsQuoteApiTests.cs`
Test first: escrever teste de integração em `LogisticsQuoteApiTests` verificando `GET /api/proposals/{id}/logistics-assessment` com item em estoque (`InStock`), item sem estoque (`OutOfStock` + `shortfallQuantity`), item livre (`FreeItem`), cubagem total, prazo padrão e isolamento por titularidade (`403`) — falhando inicialmente (RED).
Verification: build offline + execução direta de `LogisticsQuoteApiTests` + `dotnet ef migrations has-pending-model-changes --no-build`
Done when: migração `AddLogisticsQuotes` gerada sem pendências no modelo EF Core e avaliação logística de propostas passando em todos os cenários.
Depends on: —

## T2 — Abertura condicional, cancelamento, fila da Logística e resposta auditada

Covers: R2 / AC-2.1, AC-2.2, AC-2.3, AC-2.4 e R3 / AC-3.1, AC-3.2, AC-3.3, AC-3.4
Files: `src/Renaissance.Api/Logistics/LogisticsQuoteService.cs`, `src/Renaissance.Api/Logistics/LogisticsEndpoints.cs`, `src/Renaissance.Api.Tests/LogisticsQuoteApiTests.cs`
Test first: adicionar testes em `LogisticsQuoteApiTests` validando rejeição (`400`) quando há estoque e não é frete especial, abertura (`201`) com item sem estoque ou `specialFreight = true`, conflito (`409`) para duplicidade `Pending`, listagem na fila `/api/logistics/quotes` sem expor preços comerciais, resposta pela Logística (`200`), conflito (`409`) ao re-responder, cancelamento pelo vendedor e RBAC (`403`) para perfis não autorizados.
Verification: build offline + execução direta de `LogisticsQuoteApiTests`
Done when: todo o ciclo de solicitação, fila, resposta e cancelamento de cotações funciona com auditoria e RBAC verificados.
Depends on: T1

## T3 — Bloqueio de emissão com cotação pendente e detecção de revisão obsoleta (`isStale`)

Covers: R4 / AC-4.1, AC-4.2, AC-4.3, AC-4.4
Files: `src/Renaissance.Api/Proposals/ProposalService.cs`, `src/Renaissance.Api.Tests/LogisticsQuoteApiTests.cs`
Test first: adicionar teste em `LogisticsQuoteApiTests` provando que `POST /api/proposals/{id}/versions` retorna `400` enquanto houver cotação `Pending` na revisão atual, desbloqueia após resposta da Logística ou cancelamento, e marca `isStale = true` após edição do rascunho; confirmar zero regressão em `ProposalApiTests`.
Verification: build offline + execução direta de `LogisticsQuoteApiTests` e `ProposalApiTests`
Done when: trava condicional de emissão e detecção `isStale` passam junto com toda a suíte existente de propostas.
Depends on: T2

## T4 — Interface web: painel logístico no construtor de propostas e subaba Cotações de Prazo

Covers: R5 / AC-5.1, AC-5.2
Files: `src/Renaissance.Api/wwwroot/index.html`
Test first: validar sintaxe JS do script embutido e verificar que a suíte completa de testes da solução e o teste do Keel passam sem regressão.
Verification: validação sintática JS via Node (`vm.Script`) + build + execução completa de `Renaissance.Api.Tests.dll` + `node --test keel/tests/*.test.mjs`
Done when: construtor de propostas exibe estoque/cubagem/prazo padrão, permite abrir/cancelar cotação e aplicar o frete respondido; Módulo Logística exibe subaba **Cotações de Prazo** com badge de pendentes e modal de resposta; JS válido e suíte completa verde.
Depends on: T2, T3

## Progresso

### T1
Status: em revisão
RED: `LogisticsQuoteApiTests.Proposal_logistics_assessment_computes_stock_cubage_lead_time_and_enforces_ownership` exited with 1 (Expected Forbidden, Actual OK via fallback)
GREEN: execução direta (`LogisticsQuoteApiTests`) — 1/1 aprovado; migração `20261204014903_AddLogisticsQuotes` gerada e `dotnet ef migrations has-pending-model-changes` sem pendências
Review: revisado no diff local

### T2
Status: em revisão
RED: `LogisticsQuoteApiTests.Logistics_quote_lifecycle_enforces_conditional_trigger_rbac_and_hides_commercial_prices` exited with 1 (Expected BadRequest, Actual MethodNotAllowed)
GREEN: execução direta (`LogisticsQuoteApiTests`) — 2/2 aprovados, 0 falhas
Review: revisado no diff local

### T3
Status: em revisão
RED: `LogisticsQuoteApiTests.Pending_logistics_quote_blocks_proposal_issuance_and_draft_edit_marks_quote_stale` exited with 1 (Expected BadRequest, Actual Created)
GREEN: execução direta (`LogisticsQuoteApiTests` + `ProposalApiTests`) — 10/10 aprovados, 0 falhas
Review: revisado no diff local

### T4
Status: em revisão
RED: não aplicável (interface web estática integrada aos endpoints validados em T1–T3)
GREEN: validação sintática JS via `node`/`vm.Script` (`JS syntax OK (4119 lines)`); `node --test keel/tests/*.test.mjs` (1/1 aprovado); `dotnet build Renaissance.Crm.sln --no-restore -m:1 -p:NuGetAudit=false -p:UseSharedCompilation=false` (0 erros; 1 aviso NU1900 offline); execução direta completa de `Renaissance.Api.Tests.dll` (**91/91** casos aprovados, 0 falhas); `dotnet ef migrations has-pending-model-changes` (sem pendências) e `dotnet ef migrations script --idempotent` (SQL gerado com êxito). Verificações `dotnet test` via VSTest, PostgreSQL 16 real e validação interativa no navegador: não disponível nesta execução.
Review: aguardando aprovação de commit pelo usuário

## Convergência

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1 | `LogisticsQuoteApiTests.Proposal_logistics_assessment_computes_stock_cubage_lead_time_and_enforces_ownership` (AC-1.1–1.3) | verificado |
| R2 | `LogisticsQuoteApiTests.Logistics_quote_lifecycle_enforces_conditional_trigger_rbac_and_hides_commercial_prices` (AC-2.1–2.4) | verificado |
| R3 | `LogisticsQuoteApiTests.Logistics_quote_lifecycle_enforces_conditional_trigger_rbac_and_hides_commercial_prices` (AC-3.1–3.4) | verificado |
| R4 | `LogisticsQuoteApiTests.Pending_logistics_quote_blocks_proposal_issuance_and_draft_edit_marks_quote_stale`; `ProposalApiTests` (AC-4.1–4.4) | verificado |
| R5 | `src/Renaissance.Api/wwwroot/index.html` (validação sintática JS OK; verificação visual no navegador: não disponível) | verificado (estático) |
