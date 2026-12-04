# Tarefas — CRM-052

Requisitos: `requirements.md` · Design: `design.md`
Status: rascunho

## T1 — Departamento e perfil LOGISTICA com isolamento RBAC no servidor

Covers: R1 / AC-1.1, AC-1.2, AC-1.3, AC-1.4
Files: `src/Renaissance.Api/Auth/UserProfilePolicy.cs`, `src/Renaissance.Api/Auth/AuthorizationPolicies.cs`, `src/Renaissance.Api/Catalog/CatalogEndpoints.cs`, `src/Renaissance.Api.Tests/UserProfileTests.cs`, `src/Renaissance.Api.Tests/LogisticsApiTests.cs`
Test first: adicionar casos em `UserProfileTests` para `LOGISTICA`/`LOGISTICA` (válido) e combinações cruzadas inválidas, e teste de integração em `LogisticsApiTests` provando login de `LOGISTICA`, leitura de catálogo (`200`), bloqueio em `/api/clients`, `/api/opportunities` e `/api/admin/users` (`403`) — falhando inicialmente antes da mudança.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter "FullyQualifiedName~UserProfileTests|FullyQualifiedName~LogisticsApiTests|FullyQualifiedName~CatalogApiTests"`
Done when: usuário `LOGISTICA` pode ser criado pelo administrador, autentica-se com sucesso, lê o catálogo e recebe `403` em rotas exclusivas de Vendas e Administração; todos os testes existentes de autenticação e catálogo seguem verdes.
Depends on: —

## T2 — Evolução do catálogo com campos logísticos, cálculo de cubagem e migração do schema logistica

Covers: R2 / AC-2.1, AC-2.2, AC-2.3, AC-2.4
Files: `src/Renaissance.Api/Catalog/CatalogProduct.cs`, `src/Renaissance.Api/Catalog/CatalogService.cs`, `src/Renaissance.Api/Logistics/LogisticsEntities.cs`, `src/Renaissance.Api/Logistics/CubageCalculator.cs`, `src/Renaissance.Api/Logistics/LogisticsService.cs`, `src/Renaissance.Api/Logistics/LogisticsEndpoints.cs`, `src/Renaissance.Api/Data/CrmDbContext.cs`, `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api/Migrations/*`, `src/Renaissance.Api.Tests/LogisticsApiTests.cs`
Test first: testes unitários em `LogisticsApiTests` para `CubageCalculator` (25 un / 12 por caixa = 3 caixas, 0.045 m³, 13.5 kg; rejeição de quantidade 0/negativa e dimensões incompletas) e testes HTTP para `PUT /api/logistics/products/{id}/specs` (atualização sem alterar preços, conflito `409` de SKU duplicado, `403` para Comercial/Admin) e `GET /api/logistics/products/{id}/cubage`.
Verification: `dotnet build Renaissance.Crm.sln --no-restore -m:1 && dotnet test Renaissance.Crm.sln --no-restore --no-build -m:1 --filter "FullyQualifiedName~LogisticsApiTests|FullyQualifiedName~CatalogApiTests"` e `dotnet ef migrations has-pending-model-changes --project src/Renaissance.Api/Renaissance.Api.csproj --no-build`
Done when: migração `AddLogisticsBase` aplicada sem pendências no modelo EF Core; Logística atualiza specs/SKU/cubagem sem alterar preços comerciais; cálculo de cubagem funciona no servidor para Logística e Comercial.
Depends on: T1

## T3 — Estoque por lote, movimentações auditadas e trilha append-only

Covers: R3 / AC-3.1, AC-3.2, AC-3.3 e R4 / AC-4.1, AC-4.2, AC-4.3
Files: `src/Renaissance.Api/Logistics/LogisticsService.cs`, `src/Renaissance.Api/Logistics/LogisticsEndpoints.cs`, `src/Renaissance.Api/Data/CrmDbContext.cs`, `src/Renaissance.Api.Tests/LogisticsApiTests.cs`
Test first: testes de integração em `LogisticsApiTests` cobrindo criação de lotes, conflito `409` de lote duplicado por produto, ordenação FEFO, `Inbound`/`Outbound`/`Adjustment` com motivo obrigatório, bloqueio de saída abaixo do reservado (`400`), leitura de estoque pelo Comercial (`200`), bloqueio de escrita pelo Comercial (`403`), gravação de `AuditLog` e exceção append-only ao tentar editar/excluir `StockMovement`.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter "FullyQualifiedName~LogisticsApiTests"`
Done when: estoque por lote e movimentações passam todos os cenários de saldo, FEFO, auditoria, imutabilidade e RBAC.
Depends on: T2

## T4 — Matriz de prazos padronizados por país e modal

Covers: R5 / AC-5.1, AC-5.2, AC-5.3
Files: `src/Renaissance.Api/Logistics/LogisticsService.cs`, `src/Renaissance.Api/Logistics/LogisticsEndpoints.cs`, `src/Renaissance.Api.Tests/LogisticsApiTests.cs`
Test first: testes de integração em `LogisticsApiTests` cobrindo cadastro, edição, exclusão e consulta (`/lookup?country=US&modal=Air`) de prazos padronizados, normalização de país ISO-2, unicidade `(pais_destino, modal)` (`409`), rejeição de entradas inválidas (`400`), leitura pelo Comercial (`200`) e bloqueio de escrita pelo Comercial (`403`).
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter "FullyQualifiedName~LogisticsApiTests"`
Done when: CRUD e lookup de prazos padronizados funcionam com validações de integridade, auditoria e RBAC verificados.
Depends on: T2

## T5 — Interface web do Módulo Logística (Estoque, Cubagem & Prazos) e seleção de perfil LOGISTICA

Covers: R6 / AC-6.1, AC-6.2
Files: `src/Renaissance.Api/wwwroot/index.html`
Test first: verificar estrutura de navegação RBAC e validar sintaxe JS do script embutido em `index.html`, além de executar a suíte completa de testes da solução.
Verification: validação sintática JS do script de `src/Renaissance.Api/wwwroot/index.html` via Node (`node -e ...`) + `dotnet build Renaissance.Crm.sln --no-restore -m:1 && dotnet test Renaissance.Crm.sln --no-restore --no-build -m:1` + `node --test keel/tests/*.test.mjs`
Done when: menu exibe módulo Logística para usuários `LOGISTICA` e `Master global` com subabas **Estoque & Cubagem** (lotes, movimentações, specs, simulador de cubagem e histórico) e **Prazos Padronizados** (CRUD), formulário de equipe inclui perfil `LOGISTICA`, JS passa sem erros de sintaxe e toda a suíte de testes passa.
Depends on: T1, T3, T4

## Progresso

### T1
Status: em revisão
RED: `node src/Renaissance.Api.Tests/run-fact-direct.mjs Renaissance.Api.Tests.LogisticsApiTests Logistics_user_can_be_created_authenticate_read_catalog_and_is_blocked_from_sales_and_admin` exited with 1 (Expected Created, Actual BadRequest)
GREEN: execução direta via `Renaissance.Api.Tests.dll` (`UserProfileTests`, `LogisticsApiTests`, `CatalogApiTests`) — 13/13 aprovados, 0 falhas
Review: revisado no diff local

### T2
Status: em revisão
RED: `Logistics_product_specs_and_cubage_enforce_rbac_uniqueness_and_preserve_prices` exited with 1 (Expected BadRequest, Actual OK via fallback)
GREEN: execução direta (`LogisticsApiTests`, `CatalogApiTests`) — 4/4 aprovados, 0 falhas; migração `20261204011600_AddLogisticsBase` gerada e `dotnet ef migrations has-pending-model-changes` sem pendências
Review: revisado no diff local

### T3
Status: em revisão
RED: `Warehouse_stock_lots_movements_fefo_audit_and_rbac_work_end_to_end` exited with 1 (Expected Forbidden, Actual MethodNotAllowed)
GREEN: execução direta (`LogisticsApiTests`) — 5/5 aprovados, 0 falhas (incluindo `Stock_movements_are_append_only_in_db_context`)
Review: revisado no diff local

### T4
Status: em revisão
RED: `Standard_lead_times_crud_lookup_uniqueness_validation_and_rbac_work` exited with 1 (Expected Forbidden, Actual MethodNotAllowed)
GREEN: execução direta (`LogisticsApiTests`) — 6/6 aprovados, 0 falhas
Review: revisado no diff local

### T5
Status: em revisão
RED: não aplicável (HTML/JS estático integrado aos endpoints validados em T1–T4)
GREEN: validação sintática JS via `node`/`vm.Script` (`JS syntax OK (3718 lines)`); `node --test keel/tests/*.test.mjs` (1/1 aprovado); `dotnet build Renaissance.Crm.sln --no-restore -m:1 -p:NuGetAudit=false -p:UseSharedCompilation=false` (0 erros; 1 aviso NU1900 offline); execução direta completa de `Renaissance.Api.Tests.dll` (88/88 casos aprovados, 0 falhas: 65 + 23 com cwd do binário de teste); `dotnet ef migrations has-pending-model-changes` (sem pendências) e `dotnet ef migrations script --idempotent` (SQL gerado com êxito). Verificações `dotnet test` via VSTest, migração em PostgreSQL 16 real e teste interativo no navegador: não disponível nesta execução (restrição de sockets/Docker no sandbox).
Review: aguardando aprovação de commit pelo usuário

## Convergência

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1 | `UserProfileTests.Department_and_profile_combinations_are_explicitly_validated`; `LogisticsApiTests.Logistics_user_can_be_created_authenticate_read_catalog_and_is_blocked_from_sales_and_admin` (AC-1.1–1.4) | verificado |
| R2 | `LogisticsApiTests.Cubage_calculator_computes_boxes_volume_and_gross_weight_and_rejects_invalid_inputs`; `LogisticsApiTests.Logistics_product_specs_and_cubage_enforce_rbac_uniqueness_and_preserve_prices` (AC-2.1–2.4) | verificado |
| R3 | `LogisticsApiTests.Warehouse_stock_lots_movements_fefo_audit_and_rbac_work_end_to_end` (AC-3.1–3.3) | verificado |
| R4 | `LogisticsApiTests.Warehouse_stock_lots_movements_fefo_audit_and_rbac_work_end_to_end`; `LogisticsApiTests.Stock_movements_are_append_only_in_db_context` (AC-4.1–4.3) | verificado |
| R5 | `LogisticsApiTests.Standard_lead_times_crud_lookup_uniqueness_validation_and_rbac_work` (AC-5.1–5.3) | verificado |
| R6 | `src/Renaissance.Api/wwwroot/index.html` (validação sintática JS OK; navegação RBAC e modais implementados; verificação visual no navegador: não disponível) | verificado (estático) |
