# Tarefas — CRM-051

Requisitos: `requirements.md` · Design: `design.md`
Status: aprovado por Jonathan Dantas em 2026-12-01

## T1 — Configurar emitente e condições comerciais do rascunho

Covers: R1 (AC-1.1, AC-1.2), R8 (AC-8.1, AC-8.2)
Files: `src/Renaissance.Api/Company/*.cs`, `src/Renaissance.Api/Proposals/Proposal.cs`, `src/Renaissance.Api/Proposals/ProposalService.cs`, `src/Renaissance.Api/Data/CrmDbContext.cs`, `src/Renaissance.Api/Migrations/*.cs`, `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api/wwwroot/index.html`, `src/Renaissance.Api.Tests/CompanySettingsApiTests.cs`, `src/Renaissance.Api.Tests/ProposalApiTests.cs`
Test first: `Draft_commercial_terms_and_company_settings_are_validated_and_persisted` — ADM/master salva dados do emitente (`core.configuracoes_empresa`) e vendedor recebe 403 ao tentar editar; vendedor salva rascunho com desconto fixo em USD, frete em USD, validade, condições e idioma (`PT`/`EN`/`ES`) e recebe `Total = Subtotal - Desconto + Frete`; valores inválidos retornam 400 sem alterar dados salvos.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Draft_commercial_terms_and_company_settings_are_validated_and_persisted`
Done when: emitente é configurável por ADM/master via API e interface, e o rascunho calcula e persiste desconto, frete, validade, condições e idioma no servidor.
Depends on: —

## T2 — Aprovação gerencial de preço abaixo do mínimo e invalidação ao editar

Covers: R2 (AC-2.2, AC-2.3, AC-2.4)
Files: `src/Renaissance.Api/Proposals/Proposal.cs`, `src/Renaissance.Api/Proposals/ProposalService.cs`, `src/Renaissance.Api/Proposals/ProposalEndpoints.cs`, `src/Renaissance.Api/Data/CrmDbContext.cs`, `src/Renaissance.Api/Migrations/*.cs`, `src/Renaissance.Api/wwwroot/index.html`, `src/Renaissance.Api.Tests/ProposalApiTests.cs`
Test first: `Manager_approval_requires_notes_and_edits_invalidate_prior_approval` — vendedor comum recebe 403 ao aprovar; gerente recebe 400 sem observação; gerente aprova com observação registrando autor/data/observação e auditoria; editar o rascunho posteriormente mantendo item abaixo do piso invalida a aprovação e retorna o estado para pendente.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Manager_approval_requires_notes_and_edits_invalidate_prior_approval`
Done when: decisão gerencial com observação obrigatória persiste com auditoria, UI exibe a ação ao gerente/master e qualquer edição posterior invalida aprovação prévia.
Depends on: T1

## T3 — Emitir versões sequenciais imutáveis com snapshot e idempotência

Covers: R2 (AC-2.1), R3 (AC-3.1, AC-3.2, AC-3.3), R7 (AC-7.1)
Files: `src/Renaissance.Api/Proposals/Proposal.cs`, `src/Renaissance.Api/Proposals/ProposalService.cs`, `src/Renaissance.Api/Proposals/ProposalEndpoints.cs`, `src/Renaissance.Api/Data/CrmDbContext.cs`, `src/Renaissance.Api/Migrations/*.cs`, `src/Renaissance.Api/wwwroot/index.html`, `src/Renaissance.Api.Tests/ProposalApiTests.cs`
Test first: `Issued_proposal_versions_freeze_snapshots_block_unapproved_drafts_and_prevent_duplicates` — emissão sem emitente configurado ou com aprovação pendente retorna 400; outro vendedor recebe 403; emissão válida gera `v1` com snapshot completo; reenvio com mesma chave de idempotência retorna `v1` sem duplicar; após alterar cliente, emitente, catálogo e rascunho e emitir `v2`, consultar `v1` preserva todos os valores e dados originais.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Issued_proposal_versions_freeze_snapshots_block_unapproved_drafts_and_prevent_duplicates`
Done when: versões emitidas são append-only com snapshot completo, idempotência garantida e consultáveis na interface da oportunidade.
Depends on: T2

## T4 — Gerar e baixar PDF em PT / EN / ES a partir do snapshot imutável

Covers: R4 (AC-4.1, AC-4.2), R7 (AC-7.1)
Files: `src/Renaissance.Api/Proposals/ProposalPdfRenderer.cs`, `src/Renaissance.Api/Proposals/ProposalService.cs`, `src/Renaissance.Api/Proposals/ProposalEndpoints.cs`, `src/Renaissance.Api/wwwroot/index.html`, `src/Renaissance.Api.Tests/ProposalApiTests.cs`
Test first: `Proposal_version_pdf_renders_immutable_snapshot_in_selected_language_for_authorized_users` — usuário Comercial baixa PDF de `v1` (com cabeçalho `%PDF-`, `application/pdf`, rótulos no idioma escolhido e valores originais de `v1` mesmo após `v2` e mudanças cadastrais); anônimo recebe 401 e ADM comum recebe 403.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Proposal_version_pdf_renders_immutable_snapshot_in_selected_language_for_authorized_users`
Done when: download de PDF funciona para usuários autorizados em PT, EN e ES refletindo fielmente cada versão emitida.
Depends on: T3

## T5 — Registrar envio manual e resultado comercial vinculados à oportunidade

Covers: R5 (AC-5.1, AC-5.2), R6 (AC-6.1, AC-6.2), R7 (AC-7.1)
Files: `src/Renaissance.Api/Proposals/Proposal.cs`, `src/Renaissance.Api/Proposals/ProposalService.cs`, `src/Renaissance.Api/Proposals/ProposalEndpoints.cs`, `src/Renaissance.Api/Opportunities/OpportunityService.cs`, `src/Renaissance.Api/Data/CrmDbContext.cs`, `src/Renaissance.Api/Migrations/*.cs`, `src/Renaissance.Api/wwwroot/index.html`, `src/Renaissance.Api.Tests/ProposalApiTests.cs`
Test first: `Proposal_send_and_commercial_outcome_persist_and_appear_in_opportunity_timeline` — responsável ou gerente registra envio manual (data + canal) sem mover o Kanban automaticamente, registra resultado (`Pending`, `Accepted`, `Rejected`) com observação, ambos persistem na versão e aparecem em `GET /api/opportunities/{id}/timeline`; outro vendedor recebe 403; dados inválidos retornam 400.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Proposal_send_and_commercial_outcome_persist_and_appear_in_opportunity_timeline`
Done when: histórico da negociação (envios e resultados por versão) fica consultável na oportunidade após recarga, sem acionar Financeiro nem criar Invoice.
Depends on: T3

## Progresso

### T1
Status: done (479793b)
RED: `node src/Renaissance.Api.Tests/run-fact-direct.mjs Renaissance.Api.Tests.CompanySettingsApiTests Draft_commercial_terms_and_company_settings_are_validated_and_persisted` exited with 1 at 2026-12-01T15:26:15Z (Expected Unauthorized, Actual OK)
GREEN: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Draft_commercial_terms_and_company_settings_are_validated_and_persisted` exited with 0 at 2026-12-01T15:30:45Z (1/1)
Checks: Fluxo documental `node --test keel/tests/*.test.mjs` exited with 0; Build `dotnet build Renaissance.Crm.sln --no-restore -m:1` exited with 0; Testes `dotnet test Renaissance.Crm.sln --no-restore -m:1` exited with 0 (56/56); EF Core `has-pending-model-changes` e `migrations script --idempotent --no-build` exited with 0; JS syntax OK; PostgreSQL real e navegador: não disponível
Review: unavailable (isolated reviewer)

### T2
Status: done (7bc8900)
RED: `node src/Renaissance.Api.Tests/run-fact-direct.mjs Renaissance.Api.Tests.ProposalApiTests Manager_approval_requires_notes_and_edits_invalidate_prior_approval` exited with 1 at 2026-12-01T15:38:17Z (KeyNotFoundException: approvalStatus)
GREEN: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Manager_approval_requires_notes_and_edits_invalidate_prior_approval` exited with 0 at 2026-12-01T15:43:08Z (1/1)
Checks: Fluxo documental `node --test keel/tests/*.test.mjs` exited with 0; Build `dotnet build Renaissance.Crm.sln --no-restore -m:1` exited with 0; Testes `dotnet test Renaissance.Crm.sln --no-restore -m:1` exited with 0 (57/57); EF Core `has-pending-model-changes` e `migrations script --idempotent --no-build` exited with 0; JS syntax OK; PostgreSQL real e navegador: não disponível
Review: unavailable (isolated reviewer)

### T3
Status: done (326e5a0)
RED: `node src/Renaissance.Api.Tests/run-fact-direct.mjs Renaissance.Api.Tests.ProposalApiTests Issued_proposal_versions_freeze_snapshots_block_unapproved_drafts_and_prevent_duplicates` exited with 1 at 2026-12-01T16:58:43Z (Expected BadRequest, Actual MethodNotAllowed)
GREEN: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Issued_proposal_versions_freeze_snapshots_block_unapproved_drafts_and_prevent_duplicates` exited with 0 at 2026-12-01T17:02:43Z (1/1)
Checks: Fluxo documental `node --test keel/tests/*.test.mjs` exited with 0; Build `dotnet build Renaissance.Crm.sln --no-restore -m:1` exited with 0; Testes `dotnet test Renaissance.Crm.sln --no-restore -m:1` exited with 0 (58/58); EF Core `has-pending-model-changes` e `migrations script --idempotent --no-build` exited with 0; JS syntax OK; PostgreSQL real e navegador: não disponível
Review: unavailable (isolated reviewer)

### T4
Status: done (ee0fff5)
RED: `node src/Renaissance.Api.Tests/run-fact-direct.mjs Renaissance.Api.Tests.ProposalApiTests Proposal_version_pdf_renders_immutable_snapshot_in_selected_language_for_authorized_users` exited with 1 at 2026-12-01T17:07:45Z (Expected Unauthorized, Actual OK)
GREEN: `dotnet test Renaissance.Crm.sln --no-restore --no-build -m:1 --filter FullyQualifiedName~Proposal_version_pdf_renders_immutable_snapshot_in_selected_language_for_authorized_users` exited with 0 at 2026-12-01T17:12:22Z (1/1)
Checks: Fluxo documental `node --test keel/tests/*.test.mjs` exited with 0; Build `dotnet build Renaissance.Crm.sln --no-restore -m:1` exited with 0; Testes `dotnet test Renaissance.Crm.sln --no-restore --no-build -m:1` exited with 0 (59/59); JS syntax OK; PostgreSQL real e navegador: não disponível
Review: unavailable (isolated reviewer)

### T5
Status: in review
RED: `node src/Renaissance.Api.Tests/run-fact-direct.mjs Renaissance.Api.Tests.ProposalApiTests Proposal_send_and_commercial_outcome_persist_and_appear_in_opportunity_timeline` exited with 1 at 2026-12-01T17:17:03Z (Expected Forbidden, Actual MethodNotAllowed)
GREEN: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter FullyQualifiedName~Proposal_send_and_commercial_outcome_persist_and_appear_in_opportunity_timeline` exited with 0 at 2026-12-01T17:21:56Z (1/1)
Checks: Fluxo documental `node --test keel/tests/*.test.mjs` exited with 0; Build `dotnet build Renaissance.Crm.sln --no-restore -m:1` exited with 0; Testes `dotnet test Renaissance.Crm.sln --no-restore --no-build -m:1` exited with 0 (60/60); EF Core `has-pending-model-changes` e `migrations script --idempotent --no-build` exited with 0; JS syntax OK; PostgreSQL real e navegador: não disponível
Review: unavailable (isolated reviewer)

## Convergência

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1 | `CompanySettingsApiTests.Draft_commercial_terms_and_company_settings_are_validated_and_persisted` (AC-1.1, AC-1.2) | verificado |
| R2 | `ProposalApiTests.Manager_approval_requires_notes_and_edits_invalidate_prior_approval` (AC-2.2–2.4); `ProposalApiTests.Issued_proposal_versions_freeze_snapshots_block_unapproved_drafts_and_prevent_duplicates` (AC-2.1) | verificado |
| R3 | `ProposalApiTests.Issued_proposal_versions_freeze_snapshots_block_unapproved_drafts_and_prevent_duplicates` (AC-3.1–3.3) | verificado |
| R4 | `ProposalApiTests.Proposal_version_pdf_renders_immutable_snapshot_in_selected_language_for_authorized_users` (AC-4.1, AC-4.2) | verificado |
| R5 | `ProposalApiTests.Proposal_send_and_commercial_outcome_persist_and_appear_in_opportunity_timeline` (AC-5.1, AC-5.2) | verificado |
| R6 | `ProposalApiTests.Proposal_send_and_commercial_outcome_persist_and_appear_in_opportunity_timeline` (AC-6.1, AC-6.2) | verificado |
| R7 | `ProposalApiTests.Issued_proposal_versions_freeze_snapshots_block_unapproved_drafts_and_prevent_duplicates`; `ProposalApiTests.Proposal_version_pdf_renders_immutable_snapshot_in_selected_language_for_authorized_users`; `ProposalApiTests.Proposal_send_and_commercial_outcome_persist_and_appear_in_opportunity_timeline` (AC-7.1) | verificado |
| R8 | `CompanySettingsApiTests.Draft_commercial_terms_and_company_settings_are_validated_and_persisted` (AC-8.1, AC-8.2) | verificado |
