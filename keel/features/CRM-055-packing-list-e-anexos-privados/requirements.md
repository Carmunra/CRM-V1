# Requisitos — CRM-055: Packing List em PDF e Anexos Privados Controlados (SWIFT / POD)

## Contexto e problema

Com o ciclo operacional de estoque, cotações, trava financeira e expedição internacional entregue em CRM-052, CRM-053 e CRM-054, a Fase 2 da Logística ainda precisa de dois pilares documentais previstos no backlog (`CRM-027`, `CRM-031`, `CRM-032`):

1. **Packing List em PDF** derivado dos itens, lotes FEFO, caixas, cubagem (`m³`) e peso bruto (`kg`) da ordem logística (`docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md`, Tela 4; `keel/backlog.md`, `CRM-032`).
2. **Repositório de anexos privados controlados** sem URLs públicas para comprovantes bancários/SWIFT no Financeiro (`CRM-027`; Tela 3) e comprovantes de entrega (POD) / documentos de embarque (AWB, BL, documentação aduaneira) na Logística (`CRM-031`; Tela 4; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md`, §1; `docs/PRD Corporativo - CRM Renaissance.md`, §4.2, §4.3 e §5).

## Escopo incluído

- **R1 — Geração de Packing List em PDF por ordem logística (`CRM-032`):**
  - Endpoint autenticado `GET /api/logistics/orders/{id}/packing-list.pdf` gerando PDF 1.4 válido diretamente no backend (mesmo padrão sem dependências externas de `ProposalPdfRenderer`), sem expor preços unitários ou totais financeiros comerciais.
  - Conteúdo coerente com o pedido emitido e a ordem logística: cabeçalho do emitente (snapshot congelado da versão emitida ou `CompanySettings`), destinatário/endereço internacional, metadados de expedição (número do pedido, status, modal, transportadora, AWB/BL, datas), tabela de itens/volumes (SKU, descrição, quantidade, caixas estimadas, cubagem `m³`, peso bruto `kg`), quadro de alocação de lotes FEFO (lote, validade, quantidade, status reservado/baixado) e resumo de totais físicos.
  - Controle de acesso: permitido para `LOGISTICA`, `ADMINISTRATIVO`, `Master global`, `GERENTE_COMERCIAL` e `COMERCIAL` apenas quando responsável pelo pedido; bloqueado (`403`) para `FINANCEIRO` e para `COMERCIAL` de outro vendedor.
- **R2 — Armazenamento de anexos privados com validação de tipo, assinatura e tamanho (`CRM-031`):**
  - Tabela dedicada `logistica.anexos_privados` (`PrivateAttachment`) com armazenamento privado fora de `wwwroot`, abstraído por serviço dedicado, preservando nome higienizado, tipo MIME, tamanho em bytes, hash SHA-256, categoria, autor e timestamp.
  - Validação no servidor: lista restrita de tipos aceitos (`application/pdf`, `image/png`, `image/jpeg`, `image/webp`), verificação de assinatura binária (magic bytes) coerente com o MIME/extensão, tamanho máximo de 5 MB e rejeição de arquivos vazios (`400`).
  - Auditoria em `core.audit_logs` em todo upload e headers defensivos no download (`Content-Disposition: attachment`, `X-Content-Type-Options: nosniff`, `Cache-Control: no-store`).
- **R3 — Isolamento RBAC por domínio do anexo (`CRM-027`, `CRM-031`):**
  - **Comprovante de pagamento / SWIFT** (`SalesOrder`, categoria `PaymentReceipt`): upload, listagem e download restritos a `FINANCEIRO`, `ADMINISTRATIVO` e `Master global`. Perfis `LOGISTICA`, `COMERCIAL` e `GERENTE_COMERCIAL` recebem `403 Forbidden`.
  - **POD e documentos de embarque** (`LogisticsOrder`, categorias `DeliveryPod` e `ShippingDocument`): upload restrito a `LOGISTICA` e `Master global`; listagem e download permitidos para `LOGISTICA`, `ADMINISTRATIVO`, `Master global`, `GERENTE_COMERCIAL` e `COMERCIAL` titular do pedido. `FINANCEIRO` e `COMERCIAL` não titular recebem `403 Forbidden`.
  - Contadores `attachmentsCount` refletidos em `FinanceOrderView` e `LogisticsOrderView`.
- **R4 — Interface web operacional (`UX Telas 3 e 4`):**
  - Na aba **Liberação Financeira**: contador de comprovantes por pedido e modal de anexos privados para enviar e baixar comprovantes SWIFT.
  - Na subaba **Expedição Internacional**: botão **Packing List (PDF)** por ordem logística e modal de anexos privados para enviar e baixar comprovantes POD e documentos de embarque.

## Escopo excluído

- Integração direta com bucket externo AWS S3 / Cloudflare R2 (o design mantém abstração de armazenamento para troca futura sem alterar contratos HTTP).
- Exclusão definitiva de anexos já vinculados (anexos financeiros e logísticos seguem trilha imutável de auditoria nesta fase).
- Assinatura digital ICP-Brasil ou geração de Commercial Invoice (já entregue em `ProposalPdfRenderer`).

## Critérios de aceite

- **AC-1.1:** `GET /api/logistics/orders/{id}/packing-list.pdf` retorna `200 OK` com `Content-Type: application/pdf`, assinatura `%PDF-1.4`, `Cache-Control: no-store` e texto verificável contendo número do pedido, destinatário, itens, volumes/cubagem, lotes FEFO e nenhum valor monetário de venda.
- **AC-1.2:** `LOGISTICA`, `ADMINISTRATIVO`, `GERENTE_COMERCIAL`, `Master global` e o vendedor dono do pedido conseguem baixar o Packing List; `FINANCEIRO` e outro vendedor `COMERCIAL` recebem `403 Forbidden`.
- **AC-2.1:** Upload em `POST /api/finance/orders/{salesOrderId}/attachments` e `POST /api/logistics/orders/{logisticsOrderId}/attachments` aceita arquivos válidos (`PDF`, `PNG`, `JPG/JPEG`, `WEBP` até 5 MB), grava hash SHA-256 e registra trilha em `core.audit_logs`.
- **AC-2.2:** Arquivo vazio, acima de 5 MB, extensão/MIME não permitido ou conteúdo com assinatura binária incompatível (ex.: texto/script renomeado para `.pdf`) retorna `400 Bad Request` sem persistir registro.
- **AC-2.3:** Download em `GET /api/attachments/{id}/download` devolve o binário exato enviado, com `Content-Disposition: attachment`, `X-Content-Type-Options: nosniff` e `Cache-Control: no-store`, nunca expondo caminho público em `wwwroot`.
- **AC-3.1:** Anexos financeiros (`PaymentReceipt`) só podem ser enviados, listados e baixados por `FINANCEIRO`, `ADMINISTRATIVO` e `Master global`; `LOGISTICA`, `COMERCIAL` e `GERENTE_COMERCIAL` recebem `403 Forbidden`.
- **AC-3.2:** Anexos logísticos (`DeliveryPod`, `ShippingDocument`) só podem ser enviados por `LOGISTICA` e `Master global`; podem ser listados e baixados por `LOGISTICA`, `ADMINISTRATIVO`, `Master global`, `GERENTE_COMERCIAL` e vendedor titular do pedido; `FINANCEIRO` e outro vendedor recebem `403 Forbidden`.
- **AC-4.1:** A interface em `src/Renaissance.Api/wwwroot/index.html` oferece download de Packing List em PDF e modal de anexos privados em **Liberação Financeira** e **Expedição Internacional**, com sintaxe JS válida e sem regressão na suíte de testes.

## Fontes citadas

- `keel/backlog.md`: `CRM-027`, `CRM-031`, `CRM-032`.
- `docs/PRD Corporativo - CRM Renaissance.md`: §2 (RBAC), §4.2 (Financeiro / SWIFT), §4.3 (Logística / Packing List / POD), §5 (Auditoria e segurança).
- `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md`: §1 (Armazenamento privado), §3 Blocos B, D e E, §4 regra 1 (Snapshot imutável).
- `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md`: Tela 3 (Fila de Liberação Bancária) e Tela 4 (Painel Operacional Internacional).
