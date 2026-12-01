# Design — CRM-051

Gatilho: dados/migrations (condições comerciais, aprovação gerencial, versões imutáveis e eventos de acompanhamento de proposta), contratos de API (configuração da empresa emitente, aprovação, emissão versionada, download de PDF e acompanhamento) e segurança/autorização (aprovação gerencial, gestão de emitente por ADM/master e controle de download de PDF).
Requisitos: `requirements.md`

## Abordagem

A entrega estende a aplicação ASP.NET Core .NET 10 e PostgreSQL existente dentro da fronteira de Vendas/Comercial (e da tabela corporativa `core.configuracoes_empresa` já mapeada em `CrmDbContext`), sem introduzir dependências NuGet externas nem serviços adicionais.

1. **Emitente e condições comerciais (R1, R8):** adicionar módulo `CompanySettings` (rotas `/api/company-settings` e serviço com auditoria em `core.logs_auditoria`) e estender `Proposal` com `DiscountAmount`, `FreightAmount`, `ValidUntil`, `CommercialTerms` e `Language` (`PT`, `EN`, `ES`). O servidor calcula `Subtotal` e `Total = Subtotal - DiscountAmount + FreightAmount` em `decimal`.
2. **Aprovação gerencial (R2):** estender `Proposal` com `ApprovalStatus` (`NotRequired`, `Pending`, `Approved`, `Rejected`), `ApprovalDecidedByUserId`, `ApprovalDecidedAt` e `ApprovalNotes`. A decisão exige policy `CommercialManager`, observação não vazia e revisão otimista (`409` se defasada), gravando evento em `core.logs_auditoria`. Qualquer `PUT /api/proposals/{id}` recalcula os pisos e invalida uma aprovação prévia quando o rascunho continuar com item abaixo do piso.
3. **Versões imutáveis e idempotência (R3, R7):** criar tabela append-only `comercial.proposta_versoes` (`ProposalVersion`), protegida em `CrmDbContext.EnsureAppendOnlyCollections()`. Cada emissão valida aprovação (bloqueia se `PendingApproval` sem `ApprovalStatus == Approved`), valida existência de `CompanySettings`, aplica idempotência por `(ProposalId, IdempotencyKey)`, atribui `VersionNumber` sequencial por proposta e `PublicCode` único (`PROP-YYYYMMDD-XXXXXXXX-vN`), e congela um snapshot JSON imutável (`SnapshotJson`) contendo emitente, cliente, oportunidade, itens, valores, condições, validade, idioma e aprovação.
4. **PDF em PT / EN / ES sem dependência externa (R4):** implementar `ProposalPdfRenderer` em .NET puro gerando PDF 1.4 válido com fontes padrão Type1 (`Helvetica` / `Helvetica-Bold`) e codificação WinAnsi (suporte completo a acentuação em português e espanhol), paginação automática e rótulos localizados (`PT`, `EN`, `ES`). O renderer consome exclusivamente o `SnapshotJson` da versão emitida, garantindo imutabilidade e evitando SSRF (nenhuma requisição HTTP externa para `LogoUrl`).
5. **Envio manual e resultado comercial (R5, R6, R7):** criar tabela append-only `comercial.proposta_eventos` (`ProposalTrackingEvent`), protegida em `CrmDbContext.EnsureAppendOnlyCollections()`, registrando envios manuais (`Sent` com data e canal) e resultados (`OutcomeRecorded` com `Pending`, `Accepted`, `Rejected`). Os eventos aparecem tanto no resumo da versão quanto integrados cronologicamente em `GET /api/opportunities/{id}/timeline`, sem alterar automaticamente a etapa do Kanban nem acionar Financeiro/Logística.

## Arquivos, contratos e dados

| Arquivo | Mudança | Reuso ou limite |
| --- | --- | --- |
| `src/Renaissance.Api/Company/CompanySettingsService.cs` e `CompanySettingsEndpoints.cs` | `GET /api/company-settings` (`Sales` ou `Administrator`) e `PUT /api/company-settings` (`Administrator`), com validação e auditoria. | Reusa a entidade `CompanySettings` e a tabela `core.configuracoes_empresa` já existentes em `CrmDbContext.cs`. |
| `src/Renaissance.Api/Proposals/Proposal.cs` | Estender `Proposal` (condições comerciais e decisão gerencial) e adicionar `ProposalVersion` e `ProposalTrackingEvent`. | Mantém `ProposalItem` e regras de piso de CRM-050. |
| `src/Renaissance.Api/Proposals/ProposalService.cs` | Validar desconto/frete/validade/idioma; invalidar aprovação ao editar; aprovar/recusar; emitir versão com snapshot e idempotência; registrar envio e resultado. | Mantém separação de regras fora dos endpoints e reusa `LoadCatalogProductsAsync` e `EnsureCanWrite`. |
| `src/Renaissance.Api/Proposals/ProposalPdfRenderer.cs` | Gerar bytes de PDF 1.4 (`%PDF-1.4`) em `PT`/`EN`/`ES` a partir do `SnapshotJson` imutável. | Zero dependências NuGet externas; não consulta banco nem URLs externas. |
| `src/Renaissance.Api/Proposals/ProposalEndpoints.cs` | Expor `POST /api/proposals/{id}/approval`, `GET/POST /api/proposals/{id}/versions`, `GET /api/proposal-versions/{versionId}`, `GET /api/proposal-versions/{versionId}/pdf`, `POST /api/proposal-versions/{versionId}/send` e `POST /api/proposal-versions/{versionId}/outcome`. | Reusa `AuthorizationPolicies.Sales` e `AuthorizationPolicies.CommercialManager` e exceção master global. |
| `src/Renaissance.Api/Opportunities/OpportunityService.cs` | Incluir eventos de `ProposalTrackingEvent` em `GetTimelineAsync` ordenados cronologicamente com interações e mudanças de etapa. | Não altera transições do Kanban nem regras existentes de oportunidades. |
| `src/Renaissance.Api/Data/CrmDbContext.cs` e `Migrations/` | Mapear colunas/tabelas aditivas no schema `comercial`, constraints de integridade e proteção append-only para `ProposalVersion` e `ProposalTrackingEvent`. | Migrations aditivas; tabelas existentes preservadas. |
| `src/Renaissance.Api/Program.cs` | Registrar `CompanySettingsService` e mapear `MapCompanySettingsEndpoints()`. | Mantém pipeline de autenticação, usuário ativo e CSRF. |
| `src/Renaissance.Api/wwwroot/index.html` | Tela do emitente para `ADM`/master; campos comerciais e aprovação no editor de proposta; emissão, lista de versões, download de PDF e registro de envio/resultado; exibição dos novos eventos na linha do tempo. | Reusa estilos, CSRF e fluxo do diálogo de detalhes da oportunidade. |
| `src/Renaissance.Api.Tests/ProposalApiTests.cs` e `CompanySettingsApiTests.cs` | Cobrir cada regra R1–R8 em `TestServer` com EF Core InMemory. | Segue o padrão `WebApplicationFactory` existente. |

## Alternativas e consequências

| Opção | Vantagem | Custo ou risco | Decisão |
| --- | --- | --- | --- |
| Gerador PDF 1.4 nativo em .NET (`ProposalPdfRenderer`) | Zero dependências externas, compila offline (`--no-restore`), rápido, determinístico e fácil de testar com WinAnsi (PT/EN/ES). | Layout vetorial mais simples que HTML-to-PDF; sem renderização remota de imagens externas. | **Adotada** para o MVP Comercial; atende ao layout corporativo limpo acordado em Q1 sem serviço externo. |
| Biblioteca NuGet externa (QuestPDF / PdfSharp) ou serviço Python/WeasyPrint | Layouts HTML/CSS mais ricos e suporte nativo a imagens remotas. | Exige download online de pacotes/licenciamento ou segundo runtime fora do escopo atual offline. | Rejeitada nesta fase; pode substituir apenas o `ProposalPdfRenderer` futuramente sem mudar contratos nem snapshots. |
| Armazenar bytes do PDF no banco vs. renderizar do `SnapshotJson` | Renderizar do `SnapshotJson` imutável evita duplicar binários no banco e garante que `v1` nunca mude quando cadastro/catálogo mudam. | Mudanças futuras de layout visual afetariam re-renderização se não versionadas; mitigável armazenando `TemplateVersion = 1` no snapshot. | **Adotada** com `TemplateVersion = 1` no snapshot imutável. |

## Segurança, migração e observabilidade

- **Segurança:**
  - `PUT /api/company-settings` exige `AuthorizationPolicies.Administrator` (`ADM`/`ADMINISTRATIVO` ou master global); `GET /api/company-settings` exige usuário autenticado em `VENDAS` ou `ADM` (ou master global).
  - `POST /api/proposals/{id}/approval` exige `AuthorizationPolicies.CommercialManager` (e master global).
  - `GET /api/proposals/{id}/versions`, `GET /api/proposal-versions/{versionId}` e `GET /api/proposal-versions/{versionId}/pdf` exigem `AuthorizationPolicies.Sales` (negando `401` anônimo e `403` para `ADM` comum).
  - Emissão, registro de envio e registro de resultado verificam titularidade (`ownerId == actorId`) ou `CommercialManager`/master no servidor.
  - Todas as mutações continuam protegidas pelo middleware de CSRF e verificação de usuário ativo no banco.
  - Valores de propostas e conteúdo do PDF não são gravados em logs de requisição.
- **Migração:** 4 migrations aditivas pequenas (uma por tarefa que altera esquema: T1, T2, T3 e T5), validadas com `dotnet ef migrations has-pending-model-changes` e `dotnet ef migrations script --idempotent --no-build`. Aplicação em PostgreSQL real será registrada como `não disponível` se o banco não estiver ativo no ambiente.
- **Observabilidade:** eventos de alteração de `CompanySettings` e decisões de aprovação gerencial gravados em `core.logs_auditoria`; versões emitidas e eventos de envio/resultado preservam autor e timestamp UTC em coleções append-only.
