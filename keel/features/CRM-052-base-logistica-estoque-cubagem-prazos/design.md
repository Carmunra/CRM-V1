# Design — CRM-052

Gatilho: mudança de modelo de dados (evolução de `comercial.catalogo_produtos` e criação do schema `logistica` com novas tabelas), novos contratos de API e novo departamento/perfil de segurança (`LOGISTICA`).
Requisitos: `requirements.md`

## Abordagem

A implementação segue o padrão modular existente em `src/Renaissance.Api`: lógica de negócio e validações concentradas em serviços de domínio dentro de uma nova pasta `src/Renaissance.Api/Logistics/`, endpoints Minimal API finos apenas fazendo tradução HTTP e autorização por policy no servidor, e persistência via EF Core/PostgreSQL com constraints relacionais explícitas e migração versionada.

### Modelo de segurança e políticas (R1)
- Em `UserDepartments`: adicionar `Logistics = "LOGISTICA"`.
- Em `UserProfiles`: adicionar `Logistics = "LOGISTICA"`.
- Em `UserProfilePolicy.IsValidCombination`: permitir `(UserDepartments.Logistics, UserProfiles.Logistics)`.
- Em `AuthorizationPolicies`:
  - `Logistics = "logistics"`: `IsGlobalMaster || (Department == LOGISTICA && Profile == LOGISTICA)`.
  - `CatalogRead = "catalog-read"`: `IsGlobalMaster || Department == VENDAS || (Department == LOGISTICA && Profile == LOGISTICA)` — usada nos endpoints `GET` de catálogo, estoque, cubagem e prazos padronizados (mantendo `ADMINISTRATIVO` não-master sem acesso, preservando `CatalogApiTests`).
  - `Sales`, `CommercialManager` e `Administrator` permanecem inalteradas, garantindo bloqueio de `LOGISTICA` em clientes, oportunidades, propostas, gamificação, WhatsApp e administração de usuários.

### Modelo de dados e migração (R2, R3, R4, R5)
1. **Evolução de `CatalogProduct` (`comercial.catalogo_produtos`)** — todas as novas colunas são opcionais ou têm valor padrão para compatibilidade retroativa:
   - `Sku` (`sku`, varchar 60, nullable, índice único filtrado `sku IS NOT NULL` normalizado em maiúsculas).
   - `InternationalDescription` (`descricao_internacional`, varchar 400, nullable).
   - `Category` (`categoria`, varchar 100, nullable).
   - `Ncm` (`ncm`, varchar 20, nullable).
   - `NetWeightGrams` (`peso_liquido_unit_g`, numeric(12,3), nullable, check `> 0`).
   - `UnitsPerBox` (`unidades_por_caixa`, int, nullable, check `> 0`).
   - `BoxLengthCm` (`caixa_comprimento_cm`, numeric(10,2), nullable, check `> 0`).
   - `BoxWidthCm` (`caixa_largura_cm`, numeric(10,2), nullable, check `> 0`).
   - `BoxHeightCm` (`caixa_altura_cm`, numeric(10,2), nullable, check `> 0`).
   - `BoxGrossWeightKg` (`caixa_peso_bruto_kg`, numeric(12,3), nullable, check `> 0`).
   - `IsActive` (`ativo`, bool, default `true`).

2. **Schema `logistica` — novas tabelas**:
   - `logistica.estoque_lotes` (`WarehouseStockLot`):
     - `id` (uuid PK), `produto_id` (uuid FK para `comercial.catalogo_produtos`, Restrict), `lote` (varchar 80, obrigatório, normalizado em maiúsculas), `data_validade` (date, nullable), `quantidade_fisica` (int, check não negativo), `quantidade_reservada` (int, check entre 0 e `quantidade_fisica`), `revisao` (int, concurrency token, default 1), `criado_em`, `atualizado_em`.
     - Índice único: `(produto_id, lote)`.
   - `logistica.estoque_movimentacoes` (`StockMovement`, append-only):
     - `id` (uuid PK), `lote_id` (uuid FK para `logistica.estoque_lotes`, Restrict), `produto_id` (uuid FK para `comercial.catalogo_produtos`, Restrict), `tipo` (varchar 30: `Inbound`, `Outbound`, `Adjustment`, `Reservation`, `ReservationRelease`, `SeparationOutbound`), `quantidade_delta` (int), `quantidade_anterior` (int), `quantidade_nova` (int), `motivo` (varchar 500, obrigatório), `referencia_externa` (varchar 120, nullable), `usuario_id` (uuid FK para `core.usuarios`, Restrict), `ocorrido_em` (timestamptz).
     - Protegida em `CrmDbContext.EnsureAppendOnlyCollections()` contra `Modified` e `Deleted`.
   - `logistica.prazos_padronizados` (`StandardLeadTime`):
     - `id` (uuid PK), `pais_destino` (varchar 2, obrigatório, ISO-2 em maiúsculas), `modal` (varchar 20: `Air`, `Sea`, `Road`, `Courier`), `dias_uteis_estimados` (int, check positivo), `observacoes` (varchar 500, nullable), `criado_em`, `atualizado_em`.
     - Índice único: `(pais_destino, modal)`.

### Cálculo de cubagem (R2)
Classe pura `CubageCalculator` (sem dependência de EF Core ou HTTP):
- Recebe `quantity`, `UnitsPerBox`, `BoxLengthCm`, `BoxWidthCm`, `BoxHeightCm`, `BoxGrossWeightKg`.
- Valida `quantity > 0` e presença de todas as dimensões positivas.
- Calcula:
  - `EstimatedBoxes = (int)Math.Ceiling((decimal)quantity / unitsPerBox)`
  - `ExactBoxes = Math.Round((decimal)quantity / unitsPerBox, 2, MidpointRounding.AwayFromZero)`
  - `SingleBoxVolumeM3 = Math.Round((length * width * height) / 1_000_000m, 6, MidpointRounding.AwayFromZero)`
  - `TotalVolumeM3 = Math.Round(estimatedBoxes * ((length * width * height) / 1_000_000m), 4, MidpointRounding.AwayFromZero)`
  - `TotalGrossWeightKg = Math.Round(estimatedBoxes * grossWeightKg, 3, MidpointRounding.AwayFromZero)`

### Contratos de API (HTTP)
- `GET /api/catalog/products` e `GET /api/catalog/products/{id}` (policy `CatalogRead`): retornam também os campos logísticos no `CatalogProductView` (adição retrocompatível de propriedades JSON).
- `PUT /api/logistics/products/{id}/specs` (policy `Logistics`): atualiza apenas campos logísticos/cubagem + grava `AuditLog`.
- `GET /api/logistics/products/{id}/cubage?quantity=N` (policy `CatalogRead`): calcula e retorna estimativa de caixas, m³ e kg.
- `GET /api/logistics/inventory` (policy `CatalogRead`, filtros opcionais `productId`, `search`, `onlyOutOfStock`): retorna resumo consolidado por produto + lotes ordenados por FEFO.
- `POST /api/logistics/inventory/lots` (policy `Logistics`): cria lote inicial (e registra movimentação `Inbound` inicial se `initialQuantity > 0`) + `AuditLog`.
- `POST /api/logistics/inventory/lots/{lotId}/movements` (policy `Logistics`): aplica `Inbound`, `Outbound` ou `Adjustment` com `reason` obrigatório, checa concorrência otimista via `revision` opcional/atualização de token, grava `StockMovement` + `AuditLog`.
- `GET /api/logistics/inventory/movements` (policy `CatalogRead`, filtros opcionais `productId`, `lotId`): lista histórico cronológico descendente de movimentações.
- `GET /api/logistics/lead-times` (policy `CatalogRead`, filtros opcionais `country`, `modal`): lista prazos padronizados.
- `GET /api/logistics/lead-times/lookup?country=XX&modal=Air` (policy `CatalogRead`): busca prazo específico (retorna `404` se não configurado).
- `POST /api/logistics/lead-times`, `PUT /api/logistics/lead-times/{id}`, `DELETE /api/logistics/lead-times/{id}` (policy `Logistics`): gerencia matriz de prazos + `AuditLog`.

## Arquivos, contratos e dados

| Arquivo | Mudança | Reuso ou limite |
| --- | --- | --- |
| `src/Renaissance.Api/Auth/UserProfilePolicy.cs` | Adicionar `UserDepartments.Logistics` e `UserProfiles.Logistics` | Mantém combinações existentes intactas |
| `src/Renaissance.Api/Auth/AuthorizationPolicies.cs` | Adicionar policies `Logistics` e `CatalogRead` | Sem alterar policies comerciais ou administrativas |
| `src/Renaissance.Api/Catalog/CatalogProduct.cs` | Adicionar campos logísticos opcionais e `IsActive` | Compatível com `CatalogService` e `ProposalService` |
| `src/Renaissance.Api/Catalog/CatalogService.cs` | Expor campos logísticos no `CatalogProductView` | Mantém `CreateAsync`/`UpdateAsync` comerciais retrocompatíveis |
| `src/Renaissance.Api/Catalog/CatalogEndpoints.cs` | Trocar `GET` para policy `CatalogRead` | Escrita permanece exclusiva de `CommercialManager` |
| `src/Renaissance.Api/Logistics/LogisticsEntities.cs` | Entidades `WarehouseStockLot`, `StockMovement`, `StandardLeadTime` e enums | Somente modelos de domínio |
| `src/Renaissance.Api/Logistics/CubageCalculator.cs` | Cálculo puro de caixas, m³ e peso bruto | Reutilizável na CRM-053 (propostas) e CRM-055 (Packing List) |
| `src/Renaissance.Api/Logistics/LogisticsService.cs` | Regras de specs, estoque/lotes, movimentações e prazos | Sem dependência HTTP |
| `src/Renaissance.Api/Logistics/LogisticsEndpoints.cs` | Rotas `/api/logistics/*` | Handler fino com validação de policy |
| `src/Renaissance.Api/Data/CrmDbContext.cs` | Mapear novas colunas e schema `logistica` + append-only de `StockMovement` | Segue convenções existentes de nomes em português |
| `src/Renaissance.Api/Migrations/*_AddLogisticsBase.cs` | Migração EF Core reproduzível | Gerada via `dotnet ef migrations add` |
| `src/Renaissance.Api/Program.cs` | Registrar `LogisticsService` e `MapLogisticsEndpoints()` | Integração mínima no startup |
| `src/Renaissance.Api/wwwroot/index.html` | Aba Logística (Estoque/Cubagem e Prazos) + perfil `LOGISTICA` na gestão de equipe | UI segue visual Renaissance Bio Global existente |
| `src/Renaissance.Api.Tests/UserProfileTests.cs` | Cobrir combinação `LOGISTICA` | Mantém asserções existentes |
| `src/Renaissance.Api.Tests/LogisticsApiTests.cs` | Testes unitários de cubagem + testes de integração de RBAC, specs, lotes, movimentações, append-only e prazos | Padrão `WebApplicationFactory` + EF Core InMemory |

## Alternativas e consequências

| Opção | Vantagem | Custo ou risco | Decisão |
| --- | --- | --- | --- |
| Criar tabela `logistica.produtos` separada de `comercial.catalogo_produtos` | Isolamento físico imediato de catálogo | Duplicação de cadastro de SKU/nome entre Comercial e Logística, alto atrito operacional | Rejeitada |
| Enriquecer `comercial.catalogo_produtos` com colunas logísticas opcionais e endpoint separado para specs | Produto único entre Vendas e Logística; 100% retrocompatível com propostas/pedidos; preços e specs protegidos por policies distintas | Tabela compartilhada entre dois módulos | Aceita |
| Schema `logistica` dedicado dentro do mesmo PostgreSQL | Fronteira lógica clara para estoque, movimentações e prazos, mantendo transações ACID com pedidos/produtos | Compartilha banco de dados na fase atual | Aceita (confirmada pelo usuário) |
| Exigir tabela separada de países | Validação por lista fixa no banco | Sobrecarga cadastral desnecessária para ISO-2 | Rejeitada; validar formato ISO-2 (`^[A-Z]{2}$`) |

## Segurança, migração e observabilidade

- **Segurança:** validação estrita no servidor via `AuthorizationPolicies.Logistics` e `CatalogRead`; CSRF já aplicado globalmente para métodos não-GET em `Program.cs`; inputs sanitizados com limites de tamanho e checks no PostgreSQL; usuário `LOGISTICA` impedido de ler dados comerciais sensíveis (clientes, oportunidades, propostas, pedidos) ou administrar contas.
- **Migração:** colunas adicionadas em `comercial.catalogo_produtos` são nullable ou possuem default (`ativo = true`), sem perda ou reescrita de registros existentes. Schema `logistica` é criado pela migração EF Core (`AddLogisticsBase`), verificada com `dotnet ef migrations has-pending-model-changes` e `dotnet ef migrations script --idempotent`.
- **Observabilidade e auditoria:** toda criação/atualização de specs logísticas, lote, movimentação de estoque e prazo padronizado gera entrada em `core.logs_auditoria` com `UserId`, `Entity`, `EntityId`, `Action` e snapshots JSON; toda alteração de saldo gera linha imutável em `logistica.estoque_movimentacoes`.
