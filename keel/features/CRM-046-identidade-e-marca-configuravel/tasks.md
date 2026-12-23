# Tarefas — CRM-046

Requisitos: `requirements.md` · Design: `design.md`
Status: concluída

## T1 — Serviço de marca configurável, GET /api/branding e /api/health

Covers: R1 / AC-1.1, AC-1.2, AC-1.3; R2 / AC-2.1, AC-2.2
Files: `src/Renaissance.Api/Company/BrandConfiguration.cs`, `src/Renaissance.Api/Company/CompanySettingsEndpoints.cs`, `src/Renaissance.Api/Program.cs`, `src/Renaissance.Api.Tests/BrandingApiTests.cs`
Test first: Criar `BrandingApiTests.cs` verificando: (a) fallback `"Renaissance Bio"` sem configuração; (b) `Branding:BrandName = "Prime Beauty"` em `/api/branding` e `/api/health`; (c) prioridade de `CompanySettings.TradeName`; (d) ausência de campos sensíveis em `/api/branding`.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter BrandingApiTests`
Done when: `GET /api/branding` e `GET /api/health` respeitam a precedência definida e passam em todos os cenários de teste.
Depends on: —

## T2 — Remover marca fixa de PDFs, IA, WhatsApp e Gamificação

Covers: R3 / AC-3.1, AC-3.2, AC-3.3, AC-3.4
Files: `src/Renaissance.Api/Catalog/CatalogDatasheetPdfRenderer.cs`, `src/Renaissance.Api/Catalog/CatalogEndpoints.cs`, `src/Renaissance.Api/Reports/CommercialReportExportRenderer.cs`, `src/Renaissance.Api/Reports/CommercialReportEndpoints.cs`, `src/Renaissance.Api/Ai/CrmAiService.cs`, `src/Renaissance.Api/WhatsApp/WhatsAppAutomationService.cs`, `src/Renaissance.Api/WhatsApp/EvolutionWhatsAppClient.cs`, `src/Renaissance.Api/Gamification/GamificationService.cs`, `src/Renaissance.Api.Tests/BrandingApiTests.cs`
Test first: Adicionar testes em `BrandingApiTests.cs` verificando que PDF de ficha técnica, PDF de relatório comercial, texto do WhatsApp, prompt enviado ao `IGeminiClient` e nível 10 de gamificação usam `"Prime Beauty"` e não contêm `"Renaissance Bio"`.
Verification: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter BrandingApiTests`
Done when: Nenhum artefato/mensagem/prompt gerado pelo backend contém `"Renaissance Bio"` quando a instância está configurada para `"Prime Beauty"`.
Depends on: T1

## T3 — Aplicar identidade dinâmica na interface web e validar suíte completa

Covers: R4 / AC-4.1
Files: `src/Renaissance.Api/wwwroot/index.html`, `src/Renaissance.Api.Tests/BrandingApiTests.cs`
Test first: Adicionar verificação em `BrandingApiTests.cs` de que `index.html` carrega `/api/branding` e aplica marcação dinâmica (`data-brand-*`) nos elementos de marca.
Verification: `dotnet build Renaissance.Crm.sln --no-restore -m:1 && dotnet test Renaissance.Crm.sln --no-restore --no-build -m:1`
Done when: Interface atualiza título, wordmarks, modal IA e placeholders via `/api/branding` e toda a suíte de testes passa sem regressões.
Depends on: T1, T2

## Progresso

### T1

Status: concluída
RED: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter BrandingApiTests` — 3 falhas (endpoint `/api/branding` inexistente)
GREEN: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter BrandingApiTests` — 3 aprovados, 0 falhas
Review: revisado diff de `BrandConfiguration.cs`, `CompanySettingsEndpoints.cs`, `Program.cs` e `BrandingApiTests.cs`

### T2

Status: concluída
RED: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter BrandingApiTests` — falha de compilação (`GetLegendTitleAsync` ausente)
GREEN: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter BrandingApiTests` — 4 aprovados, 0 falhas
Review: verificado com busca global que nenhum artefato backend (PDFs, IA, WhatsApp, Gamificação) mantém `"Renaissance Bio"` fixo

### T3

Status: concluída
RED: `dotnet test Renaissance.Crm.sln --no-restore -m:1 --filter Static_ui_loads_dynamic_branding_without_hardcoded_renaissance_labels` — 1 falha (`/api/branding` ausente em `index.html`)
GREEN: `dotnet build Renaissance.Crm.sln --no-restore -m:1` (0 avisos, 0 erros) e `dotnet test Renaissance.Crm.sln --no-restore --no-build -m:1` — 109 aprovados, 0 falhas; `node --test keel/tests/*.test.mjs` — 1 aprovado, 0 falhas
Review: busca global em `wwwroot/index.html` confirmou 0 ocorrências fixas de `"Renaissance"`

## Convergência

| Regra | Teste ou evidência | Resultado |
| --- | --- | --- |
| R1 | `BrandingApiTests` (default, env config, CompanySettings override) | aprovado |
| R2 | `BrandingApiTests` (`/api/branding` público sem dados sensíveis, `/api/health`) | aprovado |
| R3 | `BrandingApiTests` (datasheet PDF, report PDF, WhatsApp digest/instance, AI prompt, Gamification) | aprovado |
| R4 | `BrandingApiTests` (`Static_ui_loads_dynamic_branding_without_hardcoded_renaissance_labels`) + suíte completa (109 testes) | aprovado |
