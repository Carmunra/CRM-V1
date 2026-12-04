# CRM-054 — Trava Financeira Enxuta, Reserva/Baixa de Estoque e Expedição Internacional com Ocorrências

Fonte: Terceira fatia da Fase 2 (Logística) definida em 2026-12-03, `keel/backlog.md` (CRM-026 enxuta, CRM-028, CRM-029 e CRM-030), `docs/PRD Corporativo - CRM Renaissance.md` (§2, §3, §4.2 RN-F01–02, §4.3 RN-L01–02), `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` (§3 Blocos D–E, §4 regra 4) e `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md` (§2 Telas 3 e 4 Aba 1) · Nível: with-design
Status: rascunho

## História original

> Terceira fatia da Fase 2 (Logística) conforme decisões aprovadas pelo usuário em 2026-12-03:
> - Incluir passo enxuto de liberação financeira no Pedido (Administrativo/Financeiro confirma pagamento antes de liberar para `Aguardando Separação`), respeitando a RN-F01.
> - Adotar reserva virtual de estoque na liberação do Pedido + baixa física definitiva ao iniciar `Em Separação` (RN-V02 e RN-L01).
> - Implementar o fluxo completo de expedição internacional (`Aguardando Separação` → `Em Separação` → `Expedido / Em Trânsito` → `Entregue`) e gestão de ocorrências aduaneiras/transporte com alerta destacado (RN-L02).

## Objetivo

Conectar os Pedidos comerciais (`comercial.pedidos`) à operação do galpão e expedição internacional sob trava financeira rígida no servidor, reservando estoque FEFO atomicamente na confirmação de pagamento, efetuando a baixa física única ao iniciar a separação e controlando embarque (transportadora + AWB/BL), ocorrências internacionais e conclusão da entrega (POD). [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §4.2 RN-F01–02 e §4.3 RN-L01–02; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` §3 Bloco E e §4 regra 4]

## Fora do escopo

- Geração de PDF do *Packing List* e upload/download binário privado de arquivos SWIFT/POD (pertencem à CRM-055 / CRM-031 e CRM-032). Nesta história, o comprovante de pagamento e o POD são registrados por referência textual estruturada.
- Conciliação cambial completa, múltiplos pagamentos parciais e estorno bancário (módulo Financeiro completo / decisão D5).
- Validação sanitária ANVISA / órgãos estrangeiros (CRM-038 e CRM-039).
- Dashboard executivo completo (CRM-035).

## Regras e critérios de aceite

R1. WHEN um usuário autorizado (`ADMINISTRATIVO`, `FINANCEIRO` ou `Master global`) confirmar o pagamento de um Pedido pendente THE CRM SHALL atualizar o status de pagamento para `Confirmed`, reservar virtualmente o estoque disponível por FEFO para todos os itens de catálogo do pedido e criar atomicamente uma única `LogisticsOrder` com status `AwaitingSeparation`. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §4.2 RN-F01–02; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` §4 regra 4; decisão A2/A4 de 2026-12-03]

- AC-1.1 GIVEN um Pedido (`SalesOrder`) com `PaymentStatus = Pending` cujo produto de catálogo possui 50 unidades físicas e 0 reservadas (pedido de 20 unidades) WHEN o perfil `ADMINISTRATIVO` ou `FINANCEIRO` confirmar o pagamento com referência bancária THEN o pedido passa a `Confirmed`, o lote fica com físico `50`, reservado `20` e disponível `30`, nasce exatamente uma `LogisticsOrder` em `AwaitingSeparation` e são gravados `StockMovement` (`Reservation`) e `AuditLog`.
- AC-1.2 GIVEN o mesmo Pedido já confirmado WHEN tentar confirmar pagamento novamente THEN o servidor responde `409 Conflict` sem duplicar reserva nem ordem logística.
- AC-1.3 GIVEN um Pedido com produto de catálogo sem saldo disponível suficiente (ex.: precisa de 20, só há 10 disponíveis) WHEN tentar confirmar pagamento e liberar THEN o servidor rejeita atomicamente com `400 Bad Request`, mantendo `PaymentStatus = Pending`, sem criar ordem logística nem alterar reservas.
- AC-1.4 GIVEN um usuário `COMERCIAL`, `GERENTE_COMERCIAL` ou `LOGISTICA` WHEN tentar confirmar pagamento de um Pedido THEN o servidor responde `403 Forbidden`.
- AC-1.5 GIVEN um Pedido ainda com `PaymentStatus = Pending` WHEN a Logística consultar a fila de ordens logísticas THEN o pedido não aparece na fila e não existe ordem logística para separação (RN-F01).

R2. WHEN a Logística iniciar a separação de uma ordem em `AwaitingSeparation` THE CRM SHALL transicionar o status para `InSeparation`, executar a baixa física definitiva e liberação da reserva exatamente uma vez nos lotes alocados e gravar `StockMovement` (`SeparationOutbound`) e `AuditLog`. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §4.3 RN-L01; `keel/backlog.md` CRM-028]

- AC-2.1 GIVEN uma ordem logística em `AwaitingSeparation` com reserva de 20 unidades em um lote de 50 físicos / 20 reservados WHEN a Logística chamar `POST /api/logistics/orders/{id}/start-separation` THEN a ordem passa para `InSeparation`, o lote passa a 30 físicos / 0 reservados / 30 disponíveis e é registrada uma movimentação `SeparationOutbound` com delta `-20`.
- AC-2.2 GIVEN a mesma ordem já em `InSeparation` WHEN a Logística tentar iniciar separação novamente THEN o servidor rejeita com `409 Conflict` e o estoque físico não é baixado uma segunda vez.
- AC-2.3 GIVEN um usuário `COMERCIAL`, `ADMINISTRATIVO` (não-master) ou `FINANCEIRO` WHEN tentar iniciar separação THEN o servidor responde `403 Forbidden`.

R3. WHEN a Logística expedir uma ordem em `InSeparation` ou concluir a entrega de uma ordem em `Shipped` THE CRM SHALL validar os campos obrigatórios de cada transição (transportadora + AWB/BL na expedição; data real + referência POD na entrega) e rejeitar transições fora de ordem. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §4.3; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` §3 Bloco E; `keel/backlog.md` CRM-029]

- AC-3.1 GIVEN uma ordem em `InSeparation` WHEN a Logística expedir com `carrierName = "DHL Express"`, `trackingCode = "AWB-998877"` e previsão de entrega THEN o status muda para `Shipped` com dados de rastreio e data de expedição persistidos.
- AC-3.2 GIVEN uma ordem em `AwaitingSeparation` (sem passar por separação) WHEN a Logística tentar expedir THEN o servidor rejeita com `409 Conflict`.
- AC-3.3 GIVEN uma ordem em `InSeparation` WHEN a Logística tentar expedir com `carrierName` ou `trackingCode` vazio THEN o servidor rejeita com `400 Bad Request`.
- AC-3.4 GIVEN uma ordem em `Shipped` WHEN a Logística concluir entrega com `deliveredDate` e `podReference` obrigatórios THEN o status muda para `Delivered` e rejeita futuras alterações de expedição ou ocorrências com `409 Conflict`.

R4. WHEN a Logística registrar uma ocorrência internacional em uma ordem em `Shipped` ou `DeliveryIssue` THE CRM SHALL exigir tipo, descrição e plano de ação, colocar a ordem em `DeliveryIssue` com destaque de alerta ativo (RN-L02) e retornar a ordem a `Shipped` somente quando todas as ocorrências abertas forem resolvidas. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §4.3 RN-L02; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` §3 Bloco E; `keel/backlog.md` CRM-030]

- AC-4.1 GIVEN uma ordem em `Shipped` WHEN a Logística abrir ocorrência `CustomsHold` com descrição e plano de ação THEN a ocorrência é criada como não resolvida, a ordem passa a `DeliveryIssue` e aparece na consulta de alertas ativos para `LOGISTICA`, `ADMINISTRATIVO` e `Master global`.
- AC-4.2 GIVEN uma ordem em `DeliveryIssue` com ocorrência aberta WHEN a Logística tentar concluir entrega (`Delivered`) THEN o servidor bloqueia com `409 Conflict` até a resolução da ocorrência.
- AC-4.3 GIVEN a ocorrência aberta WHEN a Logística resolvê-la com `resolutionNotes` obrigatório THEN a ocorrência é marcada como resolvida e, não havendo outras ocorrências abertas, a ordem volta automaticamente a `Shipped`, permitindo concluir a entrega.

R5. WHEN usuários autorizados acessarem a interface web THE interface SHALL exibir a liberação financeira enxuta para perfis `ADMINISTRATIVO`/`FINANCEIRO`/`Master global`, a subaba **Expedição Internacional** com destaque vermelho para ocorrências no Módulo de Logística e a opção `FINANCEIRO` na gestão de equipe. [fontes: `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md` Telas 3 e 4 Aba 1]

- AC-5.1 GIVEN um usuário `ADMINISTRATIVO`, `FINANCEIRO` ou `Master global` na aba **Liberação Financeira** WHEN confirmar o pagamento de um pedido pendente THEN o pedido muda para `Pagamento Confirmado` e passa a constar na aba **Expedição Internacional** da Logística.
- AC-5.2 GIVEN um usuário `LOGISTICA` ou `Master global` na aba **Logística → Expedição Internacional** WHEN operar uma ordem liberada THEN consegue executar separação, expedição (AWB/BL), abertura/resolução de ocorrência (com alerta vermelho destacado) e conclusão da entrega (POD).

## Obrigações explícitas

- Casos de borda: pedidos contendo apenas itens livres (`CatalogProductId == null`) podem ser liberados sem reservar lotes; pedidos com múltiplos lotes do mesmo produto distribuem a reserva por FEFO (validade mais próxima primeiro, sem validade por último) e dão baixa física exatamente nos lotes reservados; se a mesma proposta gerar vários pedidos, cada pedido tem sua própria reserva independente; departamento `FINANCEIRO` / perfil `FINANCEIRO` só acessa endpoints de liberação financeira (`PaymentRelease`) e leitura de pedidos para liberação, recebendo `403` em clientes, oportunidades, propostas, estoque e administração de usuários.
- Invariantes: relação 1:1 única `pedido_id` em `logistica.ordens_logisticas`; nenhuma ordem logística existe sem `SalesOrder.PaymentStatus == Confirmed`; `quantidade_fisica` e `quantidade_reservada` nunca ficam negativas e sempre mantêm `quantidade_reservada` menor ou igual a `quantidade_fisica`; baixa física na separação é idempotente/única.
- Comportamento existente que não muda: criação de `SalesOrder` via `POST /api/proposal-versions/{versionId}/order`, disparo WhatsApp e todos os 91 testes existentes permanecem passando sem alteração de contrato retroativo.
- Erros e respostas: validação retorna `400 Bad Request` com `{ "error": "..." }`; conflito de estado/duplicidade/concorrência retorna `409 Conflict`; recurso inexistente retorna `404 Not Found`; acesso negado retorna `403 Forbidden`.

## Perguntas e premissas

- Nenhuma pergunta em aberto.

## Conflitos entre fontes

- `docs/DER` Bloco D define a tabela `pagamentos_invoice` vinculada a `invoices`, enquanto a implementação atual utiliza `comercial.pedidos` (`SalesOrder`). Decisão aprovada pelo usuário em 2026-12-03 (A2): aplicar a trava financeira enxuta diretamente sobre `comercial.pedidos` nesta fase, mantendo o caminho limpo para expansão do módulo Financeiro completo futuramente.

## Alterações após confirmação

- Não aplicável.
