# Design — CRM-054

Gatilho: novas tabelas `logistica.ordens_logisticas`, `logistica.ordem_reservas` e `logistica.ocorrencias_logisticas`, evolução de `comercial.pedidos`, novo perfil `FINANCEIRO` e política `PaymentRelease`, e transições críticas de estoque e expedição.
Requisitos: `requirements.md`

## Abordagem

Mantemos toda a orquestração de liberação financeira enxuta, reserva FEFO, baixa física, expedição e ocorrências em um serviço dedicado `LogisticsOrderService` dentro de `src/Renaissance.Api/Logistics/`, respeitando a arquitetura modular escolhida.

### Segurança e perfis (R1–R4)
- Em `UserProfilePolicy.cs`: adicionar `UserDepartments.Finance = "FINANCEIRO"` e `UserProfiles.Finance = "FINANCEIRO"`, permitindo `(UserDepartments.Finance, UserProfiles.Finance)`.
- Em `AuthorizationPolicies.cs`:
  - `PaymentRelease = "payment-release"`: `IsGlobalMaster || (ADM + ADMINISTRATIVO) || (FINANCEIRO + FINANCEIRO)`.
  - `LogisticsAlertsRead = "logistics-alerts-read"`: `IsGlobalMaster || (LOGISTICA + LOGISTICA) || (ADM + ADMINISTRATIVO) || (FINANCEIRO + FINANCEIRO)`.
- `FINANCEIRO` não possui acesso a `Sales`, `Logistics` nem `Administrator`.

### Modelo de dados e migração (`AddLogisticsOrdersAndPaymentGate`)
1. **Evolução de `SalesOrder` (`comercial.pedidos`)**:
   - `PaymentStatus` (`status_pagamento`, varchar 20, default `Pending`, check `IN ('Pending', 'Confirmed')`).
   - `PaymentConfirmedAt` (`pagamento_confirmado_em`, timestamptz, nullable).
   - `PaymentConfirmedByUserId` (`pagamento_confirmado_por_id`, uuid FK para `core.usuarios`, nullable, Restrict).
   - `PaymentReference` (`referencia_pagamento`, varchar 200, nullable).
   - `PaymentAmountReceived` (`valor_pago_recebido`, numeric 18,2, nullable, check positivo).
2. **Tabela `logistica.ordens_logisticas` (`LogisticsOrder`)**:
   - `id` (uuid PK), `pedido_id` (uuid FK Unique para `comercial.pedidos`, Restrict), `numero_pedido` (varchar 40), `cliente_id` (uuid FK para `comercial.clientes`, Restrict).
   - `status` (varchar 30: `AwaitingSeparation`, `InSeparation`, `Shipped`, `DeliveryIssue`, `Delivered`).
   - `pais_destino` (varchar 100, nullable), `endereco_entrega` (varchar 500, nullable), `itens_snapshot_json` (jsonb).
   - `transportadora_nome` (varchar 160, nullable), `codigo_rastreio_awb_bl` (varchar 120, nullable), `modal` (varchar 20, nullable).
   - `separacao_iniciada_em`, `separacao_iniciada_por_id` (FK nullable).
   - `data_expedicao`, `previsao_entrega` (date, nullable), `expedido_por_id` (FK nullable).
   - `data_entrega_real` (date, nullable), `comprovante_pod_referencia` (varchar 500, nullable), `entregue_por_id` (FK nullable).
   - `revisao` (int concurrency token, default 1), `criado_em`, `atualizado_em`.
3. **Tabela `logistica.ordem_reservas` (`LogisticsOrderReservation`)**:
   - `id` (uuid PK), `ordem_logistica_id` (uuid FK para `logistica.ordens_logisticas`, Restrict), `produto_id` (uuid FK para `comercial.catalogo_produtos`, Restrict), `lote_id` (uuid FK para `logistica.estoque_lotes`, Restrict).
   - `quantidade` (int, check positivo), `baixada` (bool, default `false`), `criado_em`, `baixada_em` (nullable).
4. **Tabela `logistica.ocorrencias_logisticas` (`LogisticsIncident`)**:
   - `id` (uuid PK), `ordem_logistica_id` (uuid FK para `logistica.ordens_logisticas`, Restrict).
   - `tipo` (varchar 30: `CustomsHold`, `ShipmentDelay`, `Documentation`, `DamageOrLoss`).
   - `descricao` (varchar 2000), `plano_acao` (varchar 2000).
   - `resolvido` (bool, default `false`), `resolucao_notas` (varchar 2000, nullable), `resolvido_por_id` (uuid FK nullable), `resolvido_em` (timestamptz, nullable).
   - `criado_por_id` (uuid FK), `criado_em`.

### Contratos de API (HTTP)
- **Liberação financeira enxuta (`PaymentRelease`)**:
  - `GET /api/finance/orders?paymentStatus=Pending`: lista pedidos comerciais com status de pagamento, cliente, total, moeda, data e status da ordem logística vinculada (se liberada).
  - `POST /api/finance/orders/{orderId:guid}/confirm-payment`: recebe `paymentReference` (obrigatório), `amountReceived` (opcional, default `order.Total`), `paymentDate` (opcional). Confirma pagamento, reserva lotes FEFO e cria `LogisticsOrder` em `AwaitingSeparation` atomicamente.
- **Expedição e Ocorrências (`Logistics`)**:
  - `GET /api/logistics/orders?status=...`: lista ordens logísticas liberadas com itens, reservas por lote, rastreio e ocorrências.
  - `GET /api/logistics/orders/{id:guid}`: detalhe completo de uma ordem logística.
  - `POST /api/logistics/orders/{id:guid}/start-separation`: transita `AwaitingSeparation` → `InSeparation` com baixa física definitiva e liberação da reserva.
  - `POST /api/logistics/orders/{id:guid}/ship`: transita `InSeparation` → `Shipped` exigindo `carrierName` e `trackingCode`.
  - `POST /api/logistics/orders/{id:guid}/deliver`: transita `Shipped` → `Delivered` exigindo `deliveredDate` e `podReference`.
  - `POST /api/logistics/orders/{id:guid}/incidents`: registra ocorrência (`CustomsHold`, `ShipmentDelay`, `Documentation`, `DamageOrLoss`), exigindo `description` e `actionPlan`, movendo a ordem para `DeliveryIssue`.
  - `POST /api/logistics/orders/{id:guid}/incidents/{incidentId:guid}/resolve`: resolve ocorrência exigindo `resolutionNotes` e retorna a ordem a `Shipped` quando não restarem ocorrências abertas.
- **Alertas de ocorrência (`LogisticsAlertsRead`)**:
  - `GET /api/logistics/alerts`: retorna contagem e lista de ordens atualmente em `DeliveryIssue` (alerta vermelho RN-L02).

## Arquivos, contratos e dados

| Arquivo | Mudança | Reuso ou limite |
| --- | --- | --- |
| `src/Renaissance.Api/Auth/UserProfilePolicy.cs` | Adicionar `FINANCEIRO` / `FINANCEIRO` | Mantém demais combinações intactas |
| `src/Renaissance.Api/Auth/AuthorizationPolicies.cs` | Adicionar `PaymentRelease` e `LogisticsAlertsRead` | Preserva isolamento estrito entre departamentos |
| `src/Renaissance.Api/Data/CrmDbContext.cs` | Adicionar campos de pagamento em `SalesOrder` e mapear novas tabelas do schema `logistica` | Constraints e FK Unique `pedido_id` garantem integridade relacional |
| `src/Renaissance.Api/WhatsApp/WhatsAppAutomationService.cs` | Expor `PaymentStatus` no `SalesOrderView` (opcional/retrocompatível) | Mantém criação de pedido e WhatsApp intactos |
| `src/Renaissance.Api/Logistics/LogisticsEntities.cs` | Adicionar `LogisticsOrder`, `LogisticsOrderReservation`, `LogisticsIncident` e enums | Reutiliza `TransportModal` e `StockMovementType` |
| `src/Renaissance.Api/Logistics/LogisticsOrderService.cs` | Regras de confirmação de pagamento + reserva FEFO, baixa física na separação, expedição, entrega e ocorrências | Sem dependência HTTP |
| `src/Renaissance.Api/Logistics/LogisticsEndpoints.cs` | Mapear `/api/finance/orders*`, `/api/logistics/orders*` e `/api/logistics/alerts` | Handlers finos com policies no servidor |
| `src/Renaissance.Api/Program.cs` | Registrar `LogisticsOrderService` | Injeção de dependência padrão |
| `src/Renaissance.Api/Migrations/*_AddLogisticsOrdersAndPaymentGate.cs` | Migração EF Core reproduzível | Gerada via `dotnet ef migrations add` |
| `src/Renaissance.Api/wwwroot/index.html` | Aba **Liberação Financeira** + subaba **Expedição Internacional** (com alertas vermelhos e modais) + perfil `FINANCEIRO` | Visual Renaissance Bio Global |
| `src/Renaissance.Api.Tests/UserProfileTests.cs` | Cobrir combinação `FINANCEIRO` | Mantém asserções existentes |
| `src/Renaissance.Api.Tests/LogisticsOrderApiTests.cs` | Testes ponta a ponta da trava financeira, reserva FEFO, baixa única, expedição, ocorrências e RBAC | Padrão `WebApplicationFactory` + EF Core InMemory |

## Alternativas e consequências

| Opção | Vantagem | Custo ou risco | Decisão |
| --- | --- | --- | --- |
| Reservar estoque ao criar o `SalesOrder` no Comercial | Reserva imediata antes do pagamento | Exigiria rotina de expiração/estorno de reserva para pedidos não pagos; contradiz trava limpa na liberação | Reservar atomicamente na confirmação de pagamento e baixar na separação (atende RN-F01 e RN-L01 com segurança) |
| Permitir entrega (`Delivered`) mesmo com ocorrência aberta | Menos cliques em casos excepcionais | Perde rastro de resolução do incidente aduaneiro | Rejeitada; exige resolver ocorrência aberta antes de concluir entrega |

## Segurança, migração e observabilidade

- **Segurança:** `VENDAS` e `LOGISTICA` bloqueados de confirmar pagamento (`403`); `FINANCEIRO` e `ADMINISTRATIVO` (não-master) bloqueados de operar separação/expedição/ocorrências (`403`); toda operação de escrita exige sessão JWT válida e token CSRF.
- **Migração:** novas colunas em `comercial.pedidos` têm default (`Pending`) ou são nullable, sem impacto em pedidos já gravados; verificada com `has-pending-model-changes` e `migrations script --idempotent`.
- **Observabilidade:** confirmação de pagamento, reserva/baixa em `StockMovement` (append-only), início de separação, expedição, ocorrência, resolução e entrega são auditados em `core.logs_auditoria`.
