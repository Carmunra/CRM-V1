# CRM-053 — Cotações de Prazo e Integração de Estoque/Cubagem nas Propostas

Fonte: Continuação da Fase 2 (Logística), `keel/backlog.md` (CRM-019 e CRM-022), `docs/PRD Corporativo - CRM Renaissance.md` (§2, §4.1 RN-V01, §4.3), `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` (§3 Blocos B–C, §4 regra 2) e `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md` (§2 Telas 2 e 4 Aba 2) · Nível: with-design
Status: rascunho

## História original

> Segunda fatia da Fase 2 (Logística) definida no roteiro aprovado em 2026-12-03:
> Integrar a consulta de estoque disponível, cálculo de cubagem/peso e prazo padronizado ao rascunho de proposta comercial, e criar o fluxo condicional de solicitação e resposta de cotação de prazo/frete entre Vendas e Logística (CRM-019 e CRM-022).

## Objetivo

Permitir que o Comercial enxergue em tempo real, dentro do rascunho de proposta, a disponibilidade de estoque por item, o prazo padrão do destino/modal e a cubagem total estimada, acionando a fila de **Cotações de Prazo** da Logística exclusivamente quando houver item sem saldo disponível ou necessidade de frete especial, com bloqueio de emissão enquanto uma solicitação estiver pendente. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §4.1 RN-V01 e §4.3; `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md` Telas 2 e 4 Aba 2; `keel/backlog.md` CRM-019 e CRM-022]

## Fora do escopo

- Trava financeira de pagamento, reserva virtual automática de estoque em Pedidos, separação física, expedição com AWB/BL e ocorrências internacionais (pertencem à CRM-054).
- Geração de PDF do *Packing List* e armazenamento privado de anexos POD/SWIFT (pertencem à CRM-055).
- Validação sanitária ANVISA / órgãos reguladores estrangeiros (CRM-038 e CRM-039).
- Inclusão de campos de cubagem no PDF comercial existente (o layout do PDF da proposta comercial permanece inalterado nesta história).

## Regras e critérios de aceite

R1. WHEN o Comercial consultar a avaliação logística de um rascunho de proposta THE CRM SHALL calcular no servidor a disponibilidade de estoque por item de catálogo, a cubagem e peso bruto totais (quando dimensões estiverem cadastradas) e o prazo padronizado para o país de destino e modal informados. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §4.1; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md` §4 regra 2; `keel/backlog.md` CRM-022]

- AC-1.1 GIVEN um rascunho com um produto de catálogo com 100 unidades disponíveis (quantidade solicitada 25) e dimensões cadastradas, e prazo padrão configurado para `US` + `Air` de 7 dias úteis WHEN o vendedor responsável consultar `/api/proposals/{id}/logistics-assessment?country=US&modal=Air` THEN o servidor retorna o item como `InStock`, cubagem total calculada, prazo padrão de 7 dias úteis e `needsLogisticsQuote = false`.
- AC-1.2 GIVEN um rascunho com um produto de catálogo com 10 unidades disponíveis e quantidade solicitada 25 WHEN o vendedor consultar a avaliação logística THEN o servidor retorna o item como `OutOfStock` com `shortfallQuantity = 15` e `needsLogisticsQuote = true`.
- AC-1.3 GIVEN um rascunho contendo item livre (sem produto de catálogo) WHEN consultar a avaliação logística THEN o item livre é classificado como `FreeItem` sem erro e sem bloquear a avaliação dos demais itens.

R2. WHEN o Comercial abrir uma solicitação de cotação de prazo/frete para um rascunho de proposta THE CRM SHALL aceitar a abertura apenas se houver item de catálogo sem saldo disponível suficiente ou marcação explícita de frete especial, impedindo múltiplas cotações pendentes simultâneas para a mesma proposta. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §4.1 RN-V01 e §4.3; `keel/backlog.md` CRM-019]

- AC-2.1 GIVEN um rascunho com todos os itens de catálogo em estoque disponível e `specialFreight = false` WHEN o vendedor tentar abrir cotação de prazo THEN o servidor rejeita com `400 Bad Request`.
- AC-2.2 GIVEN um rascunho com item sem estoque disponível (ou com `specialFreight = true`) WHEN o vendedor responsável enviar país ISO-2 e modal válidos THEN o servidor cria a cotação com status `Pending`, congela snapshot dos itens/déficits/cubagem, registra `AuditLog` e retorna `201 Created`.
- AC-2.3 GIVEN uma proposta que já possui cotação `Pending` WHEN o vendedor tentar abrir outra cotação para a mesma proposta THEN o servidor rejeita com `409 Conflict`.
- AC-2.4 GIVEN uma proposta de outro vendedor WHEN um vendedor sem perfil gerencial tentar consultar avaliação logística ou abrir/cancelar cotação dessa proposta THEN o servidor responde `403 Forbidden`.

R3. WHEN a Logística acessar a fila de cotações de prazo e responder uma solicitação pendente THE CRM SHALL exibir somente os dados operacionais necessários (sem expor preços comerciais ou carteira de leads), persistir o prazo estimado em dias úteis, o frete opcional em USD e observações, e registrar auditoria. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §2 e §4.3; `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md` Tela 4 Aba 2]

- AC-3.1 GIVEN uma cotação `Pending` WHEN um usuário `LOGISTICA` listar `GET /api/logistics/quotes?status=Pending` THEN a solicitação aparece com cliente, país, modal, motivo do gatilho, itens, déficit de estoque e cubagem, sem incluir preços unitários nem totais financeiros da proposta.
- AC-3.2 GIVEN uma cotação `Pending` WHEN um usuário `LOGISTICA` responder com `estimatedLeadTimeDays = 14`, `estimatedFreightUsd = 380.00` e observação THEN o status muda para `Answered`, o autor/horário são registrados em `AuditLog` e o vendedor passa a ver a resposta vinculada à proposta.
- AC-3.3 GIVEN uma cotação já `Answered` ou `Cancelled` WHEN a Logística tentar responder novamente THEN o servidor responde `409 Conflict`.
- AC-3.4 GIVEN um usuário `COMERCIAL`, `GERENTE_COMERCIAL` ou `ADMINISTRATIVO` (não-master) WHEN tentar listar a fila global `/api/logistics/quotes` ou responder uma cotação THEN o servidor responde `403 Forbidden`.

R4. IF uma proposta possuir cotação de prazo com status `Pending` vinculada à revisão atual THEN THE CRM SHALL bloquear a emissão de nova versão até que a Logística responda ou o vendedor cancele a solicitação, e SHALL sinalizar `isStale = true` se o rascunho for editado após a abertura/resposta da cotação. [fontes: `docs/PRD Corporativo - CRM Renaissance.md` §4.1 RN-V01; `keel/backlog.md` CRM-019 e CRM-022]

- AC-4.1 GIVEN um rascunho com cotação `Pending` na revisão atual WHEN o vendedor tentar emitir versão (`POST /api/proposals/{id}/versions`) THEN o servidor responde `400 Bad Request` informando a pendência de prazo da Logística.
- AC-4.2 GIVEN o mesmo rascunho após a Logística responder a cotação (ou após o vendedor cancelar a cotação pendente) WHEN o vendedor emitir versão THEN a emissão é permitida normalmente (`201 Created`).
- AC-4.3 GIVEN uma proposta sem cotação pendente (fluxo comercial padrão) WHEN o vendedor emitir versão THEN o comportamento existente permanece 100% preservado.
- AC-4.4 GIVEN um rascunho com cotação respondida na revisão 1 WHEN o vendedor editar itens do rascunho (passando para revisão 2) THEN a cotação anterior aparece sinalizada com `isStale = true`.

R5. WHEN usuários autorizados utilizarem a interface web THE interface SHALL exibir os indicadores de estoque, cubagem, prazo padrão e solicitação de cotação no construtor de propostas (Tela 2) e a subaba **Cotações de Prazo** com modal de resposta no Módulo de Logística (Tela 4, Aba 2). [fonte: `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md` Telas 2 e 4 Aba 2]

- AC-5.1 GIVEN um vendedor no modal de Propostas Comerciais WHEN selecionar modal/país ou editar um rascunho THEN o painel logístico exibe status de estoque por item, cubagem total, prazo padrão ou botão para solicitar prazo à Logística e botão para aplicar o frete respondido no rascunho.
- AC-5.2 GIVEN um usuário `LOGISTICA` ou `Master global` na aba Logística WHEN abrir a subaba **Cotações de Prazo** THEN visualiza a fila de solicitações pendentes/respondidas e consegue responder prazo e frete via modal.

## Obrigações explícitas

- Casos de borda: país da oportunidade em texto livre (ex.: `"United States"`, `"Colombia"`, `"USA"`) pode ser convertido opcionalmente na UI para ISO-2, enquanto a API exige código ISO-2 válido (`2` letras) ao abrir cotação; frete estimado pela Logística é opcional (`null` ou maior ou igual a zero com até 2 casas decimais); cancelar uma cotação `Pending` muda seu status para `Cancelled` e desbloqueia a emissão ou abertura de nova cotação.
- Invariantes: apenas uma cotação `Pending` por proposta por vez; `prazo_estimado_dias` estritamente positivo entre 1 e 365 quando respondida; `frete_estimado_usd` não negativo quando informado; snapshot dos itens preservado em JSONB na cotação.
- Comportamento existente que não muda: criação, edição, aprovação de preço mínimo, emissão de versões/PDF, envio manual, resultado comercial e pedidos de propostas que não abriram cotação pendente continuam idênticos e com 100% dos 88 testes atuais passando.
- Erros e respostas: validação retorna `400 Bad Request` com `{ "error": "..." }`; duplicidade ou estado inválido retorna `409 Conflict`; recurso inexistente retorna `404 Not Found`; acesso sem permissão retorna `403 Forbidden`.

## Perguntas e premissas

- Nenhuma pergunta em aberto.

## Conflitos entre fontes

- `docs/PRD` §4.1 RN-V01 menciona bloqueio da emissão de Invoice Final quando há item sem estoque sem resposta de prazo. Como no CRM atual o Comercial gera propostas versionadas antes do Pedido, o bloqueio nesta história atua sobre propostas que possuam cotação `Pending` aberta para a revisão atual, sem quebrar propostas comerciais livres ou testes legados; a validação de estoque/reserva na emissão do Pedido entrará na CRM-054.

## Alterações após confirmação

- Não aplicável.
