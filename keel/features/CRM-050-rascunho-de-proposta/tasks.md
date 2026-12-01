# Tasks - CRM-050

Requirements: requirements.md · Design: design.md
Approved by Jonathan Dantas on 2026-11-30

<!-- frozen after approval: start -->
## T1 — Walking skeleton: salvar e reabrir um rascunho com item livre
Covers: R1 (AC-1.1), R2 (AC-2.2), R4 (AC-4.1), R6 (AC-6.1, AC-6.2)
Files: `src/Renaissance.Api/Proposals/*.cs`, `src/Renaissance.Api/Data/CrmDbContext.cs`, `src/Renaissance.Api/Migrations/*.cs`, `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api/wwwroot/index.html`, `src/Renaissance.Api.Tests/ProposalApiTests.cs`, `src/Renaissance.Api.Tests/run-fact-direct.mjs`
New structure: Proposals (module), Proposal DTOs (mapper/DTO)
Test first: `Draft_item_prices_are_calculated_and_invalid_edits_preserve_the_draft` — o responsável cria, consulta e altera um rascunho em USD; quantidade de duas para três unidades a US$ 10,00 muda o total de US$ 20,00 para US$ 30,00. Quantidades e preços inválidos são rejeitados sem alteração parcial.
Verification: `node src/Renaissance.Api.Tests/run-fact-direct.mjs Renaissance.Api.Tests.ProposalApiTests Draft_item_prices_are_calculated_and_invalid_edits_preserve_the_draft`
Done when: rascunho com item livre é consultável após recarga e o servidor retorna os valores recalculados. A migration é gerada e a tela da oportunidade abre o editor.
Depends on: —

## T2 — Proteger edição e preservar propostas independentes
Covers: R1 (AC-1.2), R4 (AC-4.2), R5 (AC-5.1, AC-5.2)
Files: `src/Renaissance.Api/Proposals/*.cs`, `src/Renaissance.Api/Data/CrmDbContext.cs`, `src/Renaissance.Api/Migrations/*.cs`, `src/Renaissance.Api/wwwroot/index.html`, `src/Renaissance.Api.Tests/ProposalApiTests.cs`
New structure: none
Test first: `Proposal_edits_respect_ownership_and_reject_stale_versions` — outro vendedor consulta e recebe 403 ao editar; gerente edita; revisão antiga recebe 409; duas propostas permanecem independentes e o total de itens distintos é conferido.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Proposal_edits_respect_ownership_and_reject_stale_versions`
Done when: titular e gerente podem salvar, a interface informa sobre conflito de revisão e uma edição não altera outras propostas.
Depends on: T1

## T3 — Cadastrar e consultar catálogo comercial
Covers: R7 (AC-7.2, AC-7.3)
Files: `src/Renaissance.Api/Catalog/*.cs`, `src/Renaissance.Api/Data/CrmDbContext.cs`, `src/Renaissance.Api/Migrations/*.cs`, `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api/wwwroot/index.html`, `src/Renaissance.Api.Tests/CatalogApiTests.cs`
New structure: Catalog (module), Catalog DTOs (mapper/DTO)
Test first: `Catalog_prices_can_be_changed_only_by_authorized_managers` — gerente cadastra e edita produto; vendedor consulta e recebe 403 ao tentar escrever; verificar também a exceção master global da CRM-006.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Catalog_prices_can_be_changed_only_by_authorized_managers`
Done when: catálogo permite leitura Comercial, a gestão está disponível aos perfis autorizados e as negativas da API preservam os preços.
Depends on: —

## T4 — Selecionar produtos e salvar preços abaixo do mínimo
Covers: R2 (AC-2.1, AC-2.2), R3 (AC-3.1, AC-3.2), R7 (AC-7.1)
Files: `src/Renaissance.Api/Proposals/*.cs`, `src/Renaissance.Api/Data/CrmDbContext.cs`, `src/Renaissance.Api/Migrations/*.cs`, `src/Renaissance.Api/wwwroot/index.html`, `src/Renaissance.Api.Tests/ProposalApiTests.cs`
New structure: none
Test first: `Catalog_quote_below_floor_persists_pending_and_preserves_prices` — seleção usa preço de referência; cotação no piso não fica pendente; cotação abaixo do piso ou sua atualização é devolvida com o estado correto após reconsulta; item livre continua disponível.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Catalog_quote_below_floor_persists_pending_and_preserves_prices`
Done when: vendedor pode combinar item livre e produto no mesmo rascunho e a recarga mostra preço cotado, total e indicação de aprovação pendente.
Depends on: T2, T3
<!-- frozen after approval: end -->

## Progress
### T1
Status: done (71e56c6)
RED evidence: `node src/Renaissance.Api.Tests/run-fact-direct.mjs Renaissance.Api.Tests.ProposalApiTests Draft_item_prices_are_calculated_and_invalid_edits_preserve_the_draft` exited with 1 at 2026-11-29T19:52:17.717Z
GREEN evidence: `node src/Renaissance.Api.Tests/run-fact-direct.mjs Renaissance.Api.Tests.ProposalApiTests Draft_item_prices_are_calculated_and_invalid_edits_preserve_the_draft` exited with 0 at 2026-11-29T19:55:41.126Z
Checks: - Fluxo documental `node --test keel/tests/*.test.mjs` exited with 0; - Build `dotnet build Renaissance.Crm.sln --no-restore -m:1` exited with 0; - Testes `dotnet test Renaissance.Crm.sln --no-restore -m:1` exited with 0
Review: unavailable (isolated reviewer)
### T2
Status: done (01230a0)
RED evidence: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Proposal_edits_respect_ownership_and_reject_stale_versions` exited with 1 at 2026-12-01T03:15:40.433Z
GREEN evidence: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Proposal_edits_respect_ownership_and_reject_stale_versions` exited with 0 at 2026-12-01T03:17:41.142Z
Checks: - Fluxo documental `node --test keel/tests/*.test.mjs` exited with 0; - Build `dotnet build Renaissance.Crm.sln --no-restore -m:1` exited with 0; - Testes `dotnet test Renaissance.Crm.sln --no-restore -m:1` exited with 0
Review: unavailable (isolated reviewer)
### T3
Status: done (f761258)
RED evidence: `node src/Renaissance.Api.Tests/run-fact-direct.mjs Renaissance.Api.Tests.CatalogApiTests Catalog_prices_can_be_changed_only_by_authorized_managers` exited with 1 at 2026-12-01T13:39:15Z (HTTP 405 MethodNotAllowed)
GREEN evidence: `node src/Renaissance.Api.Tests/run-fact-direct.mjs Renaissance.Api.Tests.CatalogApiTests Catalog_prices_can_be_changed_only_by_authorized_managers` exited with 0 at 2026-12-01T13:42:48Z; `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Catalog_prices_can_be_changed_only_by_authorized_managers` exited with 0
Checks: - Fluxo documental `node --test keel/tests/*.test.mjs` exited with 0; - Build `dotnet build Renaissance.Crm.sln --no-restore -m:1` exited with 0; - Testes `dotnet test Renaissance.Crm.sln --no-restore -m:1` exited with 0 (54/54)
Review: unavailable (isolated reviewer)
### T4
Status: in review
RED evidence: `node src/Renaissance.Api.Tests/run-fact-direct.mjs Renaissance.Api.Tests.ProposalApiTests Catalog_quote_below_floor_persists_pending_and_preserves_prices` exited with 1 at 2026-12-01T14:36:43Z (HTTP 400 BadRequest)
GREEN evidence: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Catalog_quote_below_floor_persists_pending_and_preserves_prices` exited with 0 at 2026-12-01T14:40:36Z (1/1)
Checks: - Fluxo documental `node --test keel/tests/*.test.mjs` exited with 0; - Build `dotnet build Renaissance.Crm.sln --no-restore -m:1` exited with 0; - Testes `dotnet test Renaissance.Crm.sln --no-restore -m:1` exited with 0 (55/55)
Review: unavailable (isolated reviewer)

## Implementation notes
- T1: o VSTest não se conectou ao `testhost`. Após autorização da mudança da verificação, o Keel registrou o RED com HTTP 405 no POST e o GREEN com criação, reconsulta, edição e validação de entradas. Build, verificação sintática do script da página e teste documental passaram. O EF gerou a migration aditiva e o SQL idempotente e confirmou o alinhamento do modelo. Aplicação em PostgreSQL real e teste no navegador: não disponíveis nesta execução.
- T1, 2026-11-30: após alinhar a seção `### Checks` com os comandos do projeto, o Keel registrou os três comandos com saída 0. O VSTest executou 52 testes e todos passaram. O revisor independente está indisponível. A comparação com HEAD inclui trabalho pré-existente e o Keel exige padrões de arquivos para os diretórios no plano. O fechamento e o commit permanecem pendentes.
- T1, 2026-11-30: `dotnet ef database update --no-build` aplicou as nove migrations em uma instância temporária vazia de PostgreSQL 19, incluindo as quatro do Funil e `AddFreeItemProposals`. A instância foi encerrada ao final. A execução no PostgreSQL 16 do Docker e a recarga no navegador seguem sem validação.
- T1: após os commits do Funil e da documentação, as verificações foram repetidas e o Keel confirmou que os 11 arquivos de implementação correspondem ao escopo aprovado. A revisão isolada foi registrada como indisponível porque o revisor não está configurado no projeto.
- T2, 2026-12-01: no RED, a edição do gerente retornou 403. No GREEN, outro vendedor leu o rascunho e recebeu 403 ao editar, o gerente alterou o total de US$ 10 para US$ 45, a revisão antiga retornou 409 e a outra proposta manteve US$ 20. O script da página passou no `node --check`. O revisor isolado ainda está indisponível.
- T3, 2026-12-01: T2 commitada em `01230a0`. No RED, `POST /api/catalog/products` retornou HTTP 405. No GREEN, o gerente comercial criou e editou produto em `/api/catalog/products`, o vendedor comercial consultou e recebeu 403 nas tentativas de escrita preservando o catálogo, o ADM comum recebeu 403 em leitura e escrita, o master global manteve acesso de leitura e escrita (CRM-006 R5) e entradas inválidas retornaram 400 (incluindo piso maior que referência) e 404 para ID inexistente. Migration aditiva `AddCommercialCatalog` gerada sem pendências de modelo e script SQL idempotente gerado com êxito. Build, 54/54 testes no `dotnet test`, fluxo documental e validação sintática JS de `index.html` passaram. Aplicação em PostgreSQL real e teste no navegador: não disponíveis nesta execução.
- T4, 2026-12-01: T3 commitada em `f761258`. No RED, `POST /api/opportunities/{id}/proposals` com `catalogProductId` retornou HTTP 400. No GREEN, o vendedor consultou o catálogo, criou rascunho combinando produto de catálogo (com preço de referência aplicado automaticamente) e item livre abaixo do piso sem marcar pendência, ajustou o preço exatamente para o piso (sem pendência), cotou abaixo do piso persistindo o preço e `pendingApproval = true`, preservou preço/piso avaliado após alteração posterior do catálogo, rejeitou `catalogProductId` inexistente com 400 e recalculou `pendingApproval = false` ao retornar ao novo piso. Migration aditiva `AddProposalCatalogAndPendingApproval` gerada sem pendências de modelo e script SQL idempotente gerado com êxito. Build, 55/55 testes no `dotnet test`, fluxo documental e validação sintática JS de `index.html` passaram. Aplicação em PostgreSQL real e teste no navegador: não disponíveis nesta execução.

## Story review
Review: unavailable (isolated reviewer)

## Convergence (filled at the end, checked by script)
| Rule | Evidence | Outcome |
|---|---|---|
| R1 | `ProposalApiTests.Draft_item_prices_are_calculated_and_invalid_edits_preserve_the_draft` (AC-1.1); `ProposalApiTests.Proposal_edits_respect_ownership_and_reject_stale_versions` (AC-1.2) | verified |
| R2 | `ProposalApiTests.Catalog_quote_below_floor_persists_pending_and_preserves_prices` (AC-2.1, AC-2.2); `ProposalApiTests.Draft_item_prices_are_calculated_and_invalid_edits_preserve_the_draft` (AC-2.2) | verified |
| R3 | `ProposalApiTests.Catalog_quote_below_floor_persists_pending_and_preserves_prices` (AC-3.1, AC-3.2) | verified |
| R4 | `ProposalApiTests.Draft_item_prices_are_calculated_and_invalid_edits_preserve_the_draft` (AC-4.1); `ProposalApiTests.Proposal_edits_respect_ownership_and_reject_stale_versions` (AC-4.2) | verified |
| R5 | `ProposalApiTests.Proposal_edits_respect_ownership_and_reject_stale_versions` (AC-5.1, AC-5.2) | verified |
| R6 | `ProposalApiTests.Draft_item_prices_are_calculated_and_invalid_edits_preserve_the_draft` (AC-6.1, AC-6.2) | verified |
| R7 | `CatalogApiTests.Catalog_prices_can_be_changed_only_by_authorized_managers` (AC-7.2, AC-7.3); `ProposalApiTests.Catalog_quote_below_floor_persists_pending_and_preserves_prices` (AC-7.1) | verified |
