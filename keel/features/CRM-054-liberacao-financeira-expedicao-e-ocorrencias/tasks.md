# Tarefas — CRM-054

Requisitos: `requirements.md` · Design: `design.md`
Status: rascunho

## T1 — Perfil FINANCEIRO, modelo de dados, migração e trava financeira com reserva FEFO atômica

Covers: R1 / AC-1.1, AC-1.2, AC-1.3, AC-1.4, AC-1.5
Files: `src/Renaissance.Api/Auth/UserProfilePolicy.cs`, `src/Renaissance.Api/Auth/AuthorizationPolicies.cs`, `src/Renaissance.Api/Data/CrmDbContext.cs`, `src/Renaissance.Api/WhatsApp/WhatsAppAutomationService.cs`, `src/Renaissance.Api/Logistics/LogisticsEntities.cs`, `src/Renaissance.Api/Logistics/LogisticsOrderService.cs`, `src/Renaissance.Api/Logistics/LogisticsEndpoints.cs`, `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api/Migrations/*`, `src/Renaissance.Api.Tests/UserProfileTests.cs`, `src/Renaissance.Api.Tests/LogisticsOrderApiTests.cs`
Test first: adicionar `FINANCEIRO` em `UserProfileTests` e criar teste em `LogisticsOrderApiTests` validando RN-F01 (pedido pendente não aparece na Logística), bloqueio de `COMERCIAL`/`LOGISTICA` ao confirmar pagamento (`403`), rejeição atômica quando faltar estoque (`400`), liberação bem-sucedida por `FINANCEIRO`/`ADMINISTRATIVO` com reserva FEFO em múltiplos lotes, `StockMovement` (`Reservation`), criação única de `LogisticsOrder` em `AwaitingSeparation` e bloqueio de confirmação duplicada (`409`).
Verification: build offline + execução direta de `UserProfileTests`, `LogisticsOrderApiTests` e `WhatsAppAutomationTests` + `dotnet ef migrations has-pending-model-changes --no-build`
Done when: migração `AddLogisticsOrdersAndPaymentGate` sem pendências e todos os cenários da trava financeira e reserva FEFO passam.
Depends on: —

## T2 — Separação com baixa física única, expedição (AWB/BL) e conclusão da entrega (POD)

Covers: R2 / AC-2.1, AC-2.2, AC-2.3 e R3 / AC-3.1, AC-3.2, AC-3.3, AC-3.4
Files: `src/Renaissance.Api/Logistics/LogisticsOrderService.cs`, `src/Renaissance.Api/Logistics/LogisticsEndpoints.cs`, `src/Renaissance.Api.Tests/LogisticsOrderApiTests.cs`
Test first: adicionar teste em `LogisticsOrderApiTests` validando `start-separation` (baixa física e liberação de reserva exatamente uma vez + `SeparationOutbound` + `409` na repetição), bloqueio de expedição antes da separação (`409`), validação de transportadora e AWB/BL obrigatórios (`400`), expedição válida (`Shipped`), entrega válida com data e POD (`Delivered`), bloqueio após entrega (`409`) e RBAC (`403` para não-logística).
Verification: build offline + execução direta de `LogisticsOrderApiTests`
Done when: ciclo completo de separação, baixa física definitiva, expedição e entrega verificado em testes.
Depends on: T1

## T3 — Gestão de ocorrências internacionais, bloqueio de entrega e alertas ativos (RN-L02)

Covers: R4 / AC-4.1, AC-4.2, AC-4.3
Files: `src/Renaissance.Api/Logistics/LogisticsOrderService.cs`, `src/Renaissance.Api/Logistics/LogisticsEndpoints.cs`, `src/Renaissance.Api.Tests/LogisticsOrderApiTests.cs`
Test first: adicionar teste em `LogisticsOrderApiTests` cobrindo abertura de ocorrência (`CustomsHold`) em ordem `Shipped`, transição para `DeliveryIssue`, visibilidade em `/api/logistics/alerts` para Logística e Administrativo, bloqueio de `deliver` enquanto houver ocorrência aberta (`409`), validação de campos obrigatórios (`400`), resolução com retorno automático a `Shipped` e posterior conclusão da entrega (`Delivered`).
Verification: build offline + execução direta de `LogisticsOrderApiTests`
Done when: ocorrências aduaneiras/transporte, alertas ativos e resolução passam todos os critérios.
Depends on: T2

## T4 — Interface web: aba Liberação Financeira, subaba Expedição Internacional com ocorrências e perfil FINANCEIRO

Covers: R5 / AC-5.1, AC-5.2
Files: `src/Renaissance.Api/wwwroot/index.html`
Test first: validar sintaxe JS do script embutido e executar a suíte completa de testes da solução e o teste do Keel.
Verification: validação sintática JS via Node (`vm.Script`) + build + execução completa de `Renaissance.Api.Tests.dll` + `node --test keel/tests/*.test.mjs`
Done when: UI exibe aba **Liberação Financeira** (para `ADMINISTRATIVO`, `FINANCEIRO` e `Master global`), subaba **Expedição Internacional** com alerta vermelho para ocorrências e modais operacionais na Logística, e perfil `FINANCEIRO` em Equipe & Permissões; JS válido e suíte completa verde.
Depends on: T1, T2, T3

## Progresso

### T1
Status: em revisão
RED: `UserProfileTests` e `LogisticsOrderApiTests.Payment_confirmation_enforces_rbac_atomic_fefo_reservation_and_single_logistics_order` falharam antes da implementação do perfil `FINANCEIRO` e dos endpoints `/api/finance/orders*`
GREEN: execução direta (`UserProfileTests`, `LogisticsOrderApiTests`, `WhatsAppAutomationTests`) — 16/16 aprovados, 0 falhas; migração `20261204152710_AddLogisticsOrdersAndPaymentGate` gerada e `dotnet ef migrations has-pending-model-changes --no-build` sem pendências
Review: revisado no diff local

### T2
Status: em revisão
RED: `LogisticsOrderApiTests.Separation_deducts_stock_once_and_shipment_delivery_enforce_state_machine_and_rbac` falhou antes de implementar `/start-separation`, `/ship` e `/deliver`
GREEN: execução direta (`LogisticsOrderApiTests`) — 2/2 aprovados, 0 falhas
Review: revisado no diff local

### T3
Status: em revisão
RED: `LogisticsOrderApiTests.Delivery_incidents_raise_alerts_block_delivery_and_return_to_shipped_when_resolved` falhou antes de implementar `/incidents`, `/incidents/{incidentId}/resolve` e `/api/logistics/alerts`
GREEN: execução direta (`LogisticsOrderApiTests`) — 3/3 aprovados, 0 falhas
Review: revisado no diff local

### T4
Status: em revisão
RED: não aplicável (interface web estática integrada aos endpoints validados em T1–T3)
GREEN: validação sintática JS via `node`/`vm.Script` (`JS syntax OK (4697 lines)`); `node --test keel/tests/*.test.mjs` (1/1 aprovado); `dotnet build Renaissance.Crm.sln --no-restore -m:1 -p:NuGetAudit=false -p:UseSharedCompilation=false` (0 erros; 1 aviso NU1900 offline); execução direta completa de `Renaissance.Api.Tests.dll` (**97/97** casos aprovados, 0 falhas); `dotnet ef migrations has-pending-model-changes --no-build` (sem pendências) e `dotnet ef migrations script --idempotent --no-build` (SQL gerado com êxito). Verificações `dotnet test` via VSTest, PostgreSQL 16 real e validação interativa no navegador: não disponível nesta execução.
Review: aguardando aprovação de commit pelo usuário

## Convergência

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1 | `UserProfileTests`; `LogisticsOrderApiTests.Payment_confirmation_enforces_rbac_atomic_fefo_reservation_and_single_logistics_order` (AC-1.1–1.5) | verificado |
| R2 | `LogisticsOrderApiTests.Separation_deducts_stock_once_and_shipment_delivery_enforce_state_machine_and_rbac` (AC-2.1–2.3) | verificado |
| R3 | `LogisticsOrderApiTests.Separation_deducts_stock_once_and_shipment_delivery_enforce_state_machine_and_rbac` (AC-3.1–3.4) | verificado |
| R4 | `LogisticsOrderApiTests.Delivery_incidents_raise_alerts_block_delivery_and_return_to_shipped_when_resolved` (AC-4.1–4.3) | verificado |
| R5 | `src/Renaissance.Api/wwwroot/index.html` (validação sintática JS OK; verificação visual no navegador: não disponível) | verificado (estático) |
