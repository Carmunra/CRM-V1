# Design — CRM-046

Gatilho: Novo contrato HTTP público (`GET /api/branding`), nova seção de configuração `Branding:*` e propagação da identidade de marca em serviços de domínio (PDF, IA, WhatsApp, Gamificação e UI).
Requisitos: `requirements.md`

## Abordagem

Introduzir um serviço enxuto `BrandResolver` (em `src/Renaissance.Api/Company/BrandConfiguration.cs`) alimentado por `IConfiguration` (seção `Branding`) e por `CrmDbContext` (`CompanySettings`), centralizando a resolução da marca sem alterar o esquema do banco de dados (zero migrações necessárias).

Regras atendidas:
- **R1 / R2**: `BrandOptions` lê `Branding:BrandName`, `Branding:ShortName`, `Branding:Tagline`, `Branding:AiBusinessContext`, `Branding:EmailPlaceholder`, `Branding:WhatsAppInstanceName` e `Branding:LegendTitle`. `BrandResolver.GetAsync()` consulta `CompanySettings` (`AsNoTracking`) e aplica a prioridade `TradeName` → `LegalName` → `Branding:BrandName` → `"Renaissance Bio"`. O endpoint público `GET /api/branding` retorna apenas o DTO `PublicBrandView`.
- **R3**: Os renderizadores estáticos (`CatalogDatasheetPdfRenderer.Render`, `CommercialReportExportRenderer.RenderPdf`) recebem `string? brandName = null` (com fallback `"Renaissance Bio"` para compatibilidade binária de testes existentes). `CrmAiService`, `WhatsAppAutomationService`, `GamificationService` e `EvolutionWhatsAppClient` recebem `BrandResolver` (ou `IConfiguration` no singleton `EvolutionWhatsAppClient`).
- **R4**: `wwwroot/index.html` chama `GET /api/branding` no boot (antes do login) e após salvar `CompanySettings`, atualizando elementos marcados com atributos `data-brand-*` e `document.title`.

## Arquivos, contratos e dados

| Arquivo | Mudança | Reuso ou limite |
| --- | --- | --- |
| `src/Renaissance.Api/Company/BrandConfiguration.cs` | Criar `BrandOptions`, `PublicBrandView`, `ResolvedBrand` e `BrandResolver` | Único ponto de verdade para identidade; sem lógica em endpoints |
| `src/Renaissance.Api/Company/CompanySettingsEndpoints.cs` | Mapear `GET /api/branding` (público) | Somente campos públicos não-sensíveis |
| `src/Renaissance.Api/Program.cs` | Registrar `BrandResolver` e usar nome da marca em `/api/health` | Mantém `AddDataProtection()` e JWT estáveis |
| `src/Renaissance.Api/Catalog/CatalogDatasheetPdfRenderer.cs` e `CatalogEndpoints.cs` | Aceitar e injetar `brandName` no cabeçalho/rodapé do PDF | Mantém assinatura retrocompatível |
| `src/Renaissance.Api/Reports/CommercialReportExportRenderer.cs` e `CommercialReportEndpoints.cs` | Aceitar e injetar `brandName` no rodapé do PDF | Mantém assinatura retrocompatível |
| `src/Renaissance.Api/Ai/CrmAiService.cs` | Substituir referências fixas por `BrandResolver` (`BrandName` + `AiBusinessContext`) | Evita vazar marca errada para IA |
| `src/Renaissance.Api/WhatsApp/WhatsAppAutomationService.cs` e `EvolutionWhatsAppClient.cs` | Usar marca configurada nos textos e nome padrão da instância Evolution | Fallback para `"renaissance-crm"` se não configurado |
| `src/Renaissance.Api/Gamification/GamificationService.cs` | Usar `LegendTitle` configurável no nível 10 | Mantém demais níveis inalterados |
| `src/Renaissance.Api/wwwroot/index.html` | Buscar `/api/branding` no boot e atualizar título, wordmarks, modal IA e placeholders | Sem build step extra; compatível com interface estática atual |
| `src/Renaissance.Api.Tests/BrandingApiTests.cs` | Testes de integração para defaults, `Branding:*`, `CompanySettings`, privacidade de `/api/branding`, PDFs, IA, WhatsApp e Gamificação | Cobertura de R1–R4 |

## Alternativas e consequências

| Opção | Vantagem | Custo ou risco | Decisão |
| --- | --- | --- | --- |
| Configuração via `Branding:*` + override por `CompanySettings` (sem migração de DB) | Zero risco de migração; funciona no primeiro boot antes de cadastrar `CompanySettings` e permite ajuste pelo admin na UI | Campos extras como `AiBusinessContext` ficam em variável de ambiente | **Adotada** |
| Adicionar colunas de branding/IA na tabela `CompanySettings` | Tudo editável via UI | Exige nova migração EF Core e mais superfície de formulário para algo que só muda por instância | Descartada por ora (pode evoluir se necessário) |

## Segurança, migração e observabilidade

- **Segurança**: `GET /api/branding` é intencionalmente anônimo para estilizar a tela de login; por isso seu DTO (`PublicBrandView`) é estritamente limitado a `brandName`, `shortName`, `tagline`, `emailPlaceholder` e `logoUrl`, jamais incluindo `taxId`, `address`, `phone`, `contactEmail` ou `internationalBankDetails`.
- **Migração**: não aplicável — nenhuma alteração de esquema de banco de dados.
- **Observabilidade**: `/api/health` passa a refletir `application = "{BrandName} CRM"`, facilitando identificar qual instância está respondendo em monitoramento.
