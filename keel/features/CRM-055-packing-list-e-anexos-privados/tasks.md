# Tarefas — CRM-055

Requisitos: `requirements.md` · Design: `design.md`
Status: rascunho

## T1 — Packing List em PDF (`PackingListPdfRenderer` + endpoint + RBAC)

Covers: R1 / AC-1.1, AC-1.2
Files: `src/Renaissance.Api/Logistics/PackingListPdfRenderer.cs`, `src/Renaissance.Api/Logistics/LogisticsOrderService.cs`, `src/Renaissance.Api/Logistics/LogisticsEndpoints.cs`, `src/Renaissance.Api.Tests/LogisticsDocumentsApiTests.cs`
Test first: criar `LogisticsDocumentsApiTests` validando `GET /api/logistics/orders/{id}/packing-list.pdf` — cabeçalho `%PDF-1.4`, `application/pdf`, `Cache-Control: no-store`, presença de número do pedido, cliente, itens, caixas/cubagem/peso e lotes FEFO, ausência de preços comerciais, acesso permitido a `LOGISTICA`, `ADMINISTRATIVO`, `GERENTE_COMERCIAL` e vendedor titular, e bloqueio (`403`) para `FINANCEIRO` e outro vendedor.
Verification: build offline + execução direta de `LogisticsDocumentsApiTests`
Done when: Packing List em PDF é gerado com dados físicos/lotes coerentes e matriz RBAC verificada em teste verde.
Depends on: —

## T2 — Modelo `logistica.anexos_privados`, migração, upload seguro e RBAC de anexos

Covers: R2 / AC-2.1, AC-2.2, AC-2.3 e R3 / AC-3.1, AC-3.2
Files: `src/Renaissance.Api/Logistics/LogisticsEntities.cs`, `src/Renaissance.Api/Data/CrmDbContext.cs`, `src/Renaissance.Api/Logistics/PrivateAttachmentService.cs`, `src/Renaissance.Api/Logistics/LogisticsOrderService.cs`, `src/Renaissance.Api/Logistics/LogisticsEndpoints.cs`, `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api/Migrations/*`, `src/Renaissance.Api.Tests/LogisticsDocumentsApiTests.cs`
Test first: adicionar testes em `LogisticsDocumentsApiTests` validando rejeição (`400`) para arquivo vazio, tipo inválido, magic bytes falsificados e arquivo acima de 5 MB; upload e download de comprovante SWIFT (`PaymentReceipt`) restritos a `FINANCEIRO`/`ADMINISTRATIVO` (`403` para `LOGISTICA`/`COMERCIAL`/`GERENTE_COMERCIAL`); upload de POD/documento logístico restrito a `LOGISTICA` com download autorizado a `LOGISTICA`, `ADMINISTRATIVO`, `GERENTE_COMERCIAL` e vendedor titular (`403` para `FINANCEIRO` e outro vendedor); verificação de `SHA-256`, headers defensivos, `attachmentsCount` nos DTOs e registro em `core.audit_logs`.
Verification: build offline + execução direta de `LogisticsDocumentsApiTests` e `LogisticsOrderApiTests` + `dotnet ef migrations has-pending-model-changes --no-build`
Done when: migração `AddPrivateAttachments` sem pendências e todos os cenários de upload, validação binária, download e RBAC passam.
Depends on: T1

## T3 — Interface web: Packing List PDF e modal de anexos privados em Financeiro e Logística

Covers: R4 / AC-4.1
Files: `src/Renaissance.Api/wwwroot/index.html`
Test first: validar sintaxe JS do script embutido e executar a suíte completa de testes da solução e o teste do Keel.
Verification: validação sintática JS via Node (`vm.Script`) + build + execução completa de `Renaissance.Api.Tests.dll` + `node --test keel/tests/*.test.mjs` + `dotnet ef migrations script --idempotent --no-build`
Done when: UI exibe download de **Packing List (PDF)** nos cards de Expedição Internacional e modal **Anexos Privados** (SWIFT no Financeiro; POD/Documentos na Logística), com JS válido e toda a suíte verde.
Depends on: T1, T2

## Progresso

### T1
Status: pendente
RED: não executado
GREEN: não executado
Review: pendente

### T2
Status: pendente
RED: não executado
GREEN: não executado
Review: pendente

### T3
Status: pendente
RED: não executado
GREEN: não executado
Review: pendente

## Convergência

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1 | pendente | pendente |
| R2 | pendente | pendente |
| R3 | pendente | pendente |
| R4 | pendente | pendente |
