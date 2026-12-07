# Design Técnico — CRM-055: Packing List em PDF e Anexos Privados Controlados

## 1. Visão arquitetural

A solução permanece contida no módulo `src/Renaissance.Api/Logistics/` e no esquema PostgreSQL `logistica`, sem adicionar dependências externas NuGet e preservando o padrão arquitetural da aplicação:

- **Geração de PDF:** classe pura `PackingListPdfRenderer` no mesmo padrão de `ProposalPdfRenderer` (PDF 1.4 multipágina com paleta visual Renaissance Forest Green & Cream, fontes padrão Helvetica/Helvetica-Bold e suporte completo a acentuação WinAnsi).
- **Armazenamento de anexos privados:** tabela `logistica.anexos_privados` (`PrivateAttachment`) armazenando metadados e `conteudo_bytes` (`bytea`) transacionalmente no PostgreSQL, encapsulado por `PrivateAttachmentService`. Isso elimina URLs públicas em `wwwroot`, previne path traversal, mantém consistência ACID com auditoria em `core.audit_logs` e funciona de forma determinística tanto no PostgreSQL 16 (Railway) quanto nos testes InMemory. A leitura/gravação do payload fica isolada em `IPrivateAttachmentBinaryStore` (implementação padrão em banco) para permitir troca futura por S3/R2 sem alterar contratos HTTP.

## 2. Modelo de dados e migração

Nova entidade em `src/Renaissance.Api/Logistics/LogisticsEntities.cs` mapeada em `CrmDbContext` (`logistica.anexos_privados`):

- `AttachmentOwnerType` (enum salvo como string): `SalesOrder`, `LogisticsOrder`
- `AttachmentCategory` (enum salvo como string): `PaymentReceipt`, `DeliveryPod`, `ShippingDocument`
- `PrivateAttachment`:
  - `Id` (`uuid`, PK)
  - `OwnerType` (`varchar(32)`, obrigatório)
  - `OwnerId` (`uuid`, obrigatório — referencia `SalesOrder.Id` ou `LogisticsOrder.Id`)
  - `Category` (`varchar(32)`, obrigatório)
  - `FileName` (`varchar(180)`, obrigatório — nome sanitizado)
  - `ContentType` (`varchar(100)`, obrigatório)
  - `SizeBytes` (`bigint`, obrigatório, `CheckConstraint` positivo até 5.242.880 bytes)
  - `Sha256Hash` (`varchar(64)`, obrigatório)
  - `ContentBytes` (`bytea`, obrigatório)
  - `Notes` (`varchar(500)`, opcional)
  - `UploadedByUserId` (`uuid`, FK para `core.users`, `DeleteBehavior.Restrict`)
  - `UploadedAt` (`timestamptz`, obrigatório)
  - Índice composto: `ix_anexos_privados_owner` em `(owner_type, owner_id, uploaded_at)`.

Migração EF Core: `AddPrivateAttachments`.

## 3. Contratos HTTP e matriz de autorização

Todos os endpoints exigem sessão autenticada e CSRF em mutações (`POST`).

| Método e Rota | Permissão | Descrição |
| --- | --- | --- |
| `GET /api/logistics/orders/{id}/packing-list.pdf` | `LOGISTICA`, `ADMINISTRATIVO`, `Master global`, `GERENTE_COMERCIAL`, ou `COMERCIAL` dono do pedido | Gera e retorna o Packing List em PDF (`application/pdf`, `no-store`) |
| `GET /api/finance/orders/{salesOrderId}/attachments` | `PaymentRelease` (`FINANCEIRO`, `ADMINISTRATIVO`, `Master global`) | Lista metadados dos comprovantes do pedido financeiro |
| `POST /api/finance/orders/{salesOrderId}/attachments` | `PaymentRelease` | Upload `multipart/form-data` (`file`, `notes` opcional; categoria fixa `PaymentReceipt`) |
| `GET /api/logistics/orders/{logisticsOrderId}/attachments` | `LOGISTICA`, `ADMINISTRATIVO`, `Master global`, `GERENTE_COMERCIAL`, ou `COMERCIAL` dono do pedido | Lista metadados dos anexos (`DeliveryPod`, `ShippingDocument`) da ordem logística |
| `POST /api/logistics/orders/{logisticsOrderId}/attachments` | `Logistics` (`LOGISTICA`, `Master global`) | Upload `multipart/form-data` (`file`, `category`: `DeliveryPod` ou `ShippingDocument`, `notes` opcional) |
| `GET /api/attachments/{attachmentId}/download` | Verificada no servidor conforme `OwnerType` do anexo (mesmas regras das listagens acima) | Retorna binário com `Content-Disposition: attachment`, `X-Content-Type-Options: nosniff` e `Cache-Control: no-store` |

### Validação de segurança no upload

1. `file` obrigatório e tamanho entre `1` byte e `5.242.880` bytes (5 MB).
2. Allowlist de extensão e MIME:
   - `.pdf` -> `application/pdf` (assinatura inicial `%PDF-`)
   - `.png` -> `image/png` (assinatura `89 50 4E 47 0D 0A 1A 0A`)
   - `.jpg` / `.jpeg` -> `image/jpeg` (assinatura `FF D8 FF`)
   - `.webp` -> `image/webp` (assinatura `RIFF` + `WEBP` nos bytes 8..11)
3. Nome de arquivo sanitizado via `Path.GetFileName`, removendo caracteres de controle/aspas e limitando a 180 caracteres.
4. Registro imediato em `core.audit_logs` (`Action = "PrivateAttachmentUploaded"`).

## 4. Evolução de DTOs e UI

- `FinanceOrderView` passa a expor `AttachmentsCount` (contagem de anexos `SalesOrder`).
- `LogisticsOrderView` passa a expor `AttachmentsCount` (contagem de anexos `LogisticsOrder`).
- Em `src/Renaissance.Api/wwwroot/index.html`:
  - Na tabela de **Liberação Financeira**: exibe badge/botão `Comprovantes (N)` abrindo o modal `#attachments-modal` no modo `finance`.
  - Nos cards de **Expedição Internacional**: exibe botão `Packing List (PDF)` (download via `fetch` autenticado ou link direto) e botão `Anexos / POD (N)` abrindo `#attachments-modal` no modo `logistics` (com seletor de categoria `DeliveryPod` / `ShippingDocument`).
  - O modal `#attachments-modal` usa `FormData` com cabeçalho `X-CSRF-TOKEN` e monta a listagem com `document.createElement` + `textContent` (sem `innerHTML` com dados do usuário).

## 5. Riscos e mitigações

- **Arquivos grandes sobrecarregando memória:** limite rígido de 5 MB no serviço e na configuração de leitura do request; projeção explícita sem carregar `ContentBytes` em queries de listagem.
- **Vazamento de anexo financeiro para Vendas/Logística:** validação centralizada no servidor em `PrivateAttachmentService.AuthorizeReadAsync` usando `OwnerType` e `SalesOrder.ResponsibleUserId`, coberta por testes negativos (`403`).
- **Preços comerciais vazando no Packing List:** `PackingListData` recebe exclusivamente dados físicos/logísticos e de identificação (sem `UnitPrice`, `LineTotal`, `Subtotal`, `Total` ou `FreightAmount`), validado por asserção negativa no teste de integração.
