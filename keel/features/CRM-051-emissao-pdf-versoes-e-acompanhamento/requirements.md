# CRM-051 — Emissão de PDF, versões imutáveis e acompanhamento de proposta

Fonte: [Chat 7](../../../docs/Roteiro%20de%20trabalho%20-%20MVP%20Comercial.md#chat-7--pdf-versões-e-acompanhamento) · Pasta: `keel/features/CRM-051-emissao-pdf-versoes-e-acompanhamento/` · Nível: with-design
Status: aprovado por Jonathan Dantas em 2026-12-01

## História original

> ## Chat 7 — PDF, versões e acompanhamento
>
> Retome a história aprovada da proposta, o modelo visual escolhido e o código do rascunho. Apresente as tarefas para revisão. Implemente a emissão do PDF com identificador e versão. Preserve o conteúdo de cada emissão e registre o envio manual e o resultado comercial na oportunidade.
>
> **Saída esperada** — PDF pronto para envio e histórico da negociação consultável. Emita uma proposta, gere uma revisão e recupere a versão anterior com seus valores e conteúdo originais.

## Objetivo

Permitir que o Comercial configure condições comerciais (desconto fixo em USD, frete em USD, validade, condições e idioma PT/EN/ES), resolva aprovações gerenciais de preço abaixo do mínimo, emita versões sequenciais imutáveis da proposta comercial em PDF com identificador e versão a partir dos dados cadastrados da empresa emitente (`core.configuracoes_empresa`), baixe o PDF de qualquer versão emitida e registre envio manual e resultado comercial vinculados à oportunidade. [fontes: `docs/Roteiro de trabalho - MVP Comercial.md`, Chat 7; `docs/MVP Comercial - Escopo e Fluxo.md`, “Fluxo mínimo de ponta a ponta”, passos 4–6; `keel/features/CRM-050-rascunho-de-proposta/requirements.md`, “Out of scope”; decisões do usuário Q1–Q5 em 2026-12-01]

## Fora do escopo

- Invoice final (Pedido), criação de cobrança, fila financeira, confirmação de pagamento, reserva de estoque, cubagem, Packing List e liberação logística. [fontes: `docs/MVP Comercial - Escopo e Fluxo.md`, “Decisão proposta para o MVP” e “Fora da primeira entrega”; `keel/features/CRM-001-mapear-processo-atual/requirements.md`, “Fora do escopo”]
- Envio automático por e-mail/WhatsApp ou integração com gateways externos; no MVP o envio é registrado manualmente. [fonte: `docs/MVP Comercial - Escopo e Fluxo.md`, “Fluxo mínimo de ponta a ponta”, passo 5]
- Serviços independentes de Logística ou RH em execução; toda a história pertence a Vendas/Comercial e à configuração corporativa existente. [fonte: `keel/product.md`, “Direção técnica proposta”]

## Regras e critérios de aceite

R1. WHEN o responsável ou a gerência comercial salvar um rascunho com desconto fixo em USD, frete em USD, validade, condições comerciais ou idioma (`PT`, `EN` ou `ES`) THE CRM SHALL validar os campos no servidor e calcular `Subtotal` e `Total = Subtotal - Desconto + Frete` em USD sem aceitar totais enviados pelo cliente. [fontes: `keel/features/CRM-050-rascunho-de-proposta/requirements.md`, “Out of scope”; `docs/MVP Comercial - Escopo e Fluxo.md`, “Fluxo mínimo de ponta a ponta”, passo 4 e “Regras observáveis”, item 4; `keel/features/CRM-001-mapear-processo-atual/requirements.md`, R6; decisão Q2 e Q4 em 2026-12-01]

- AC-1.1 GIVEN um rascunho com itens totalizando US$ 100,00 WHEN o responsável informar desconto de US$ 15,00, frete de US$ 25,00, validade, condições comerciais e idioma `EN` e salvar THEN a reconsulta retorna subtotal US$ 100,00, desconto US$ 15,00, frete US$ 25,00, total US$ 110,00 e idioma `EN`.
- AC-1.2 GIVEN valores inválidos (frete negativo, desconto negativo ou maior que o subtotal, mais de duas casas decimais ou idioma fora de `PT`/`EN`/`ES`) WHEN o usuário tentar salvar THEN o servidor retorna `400` e preserva os dados já salvos.

R2. IF um rascunho estiver marcado como pendente de aprovação por conter item de catálogo abaixo do preço mínimo THEN THE CRM SHALL bloquear a emissão até que um gerente comercial (ou master global) registre aprovação explícita com observação obrigatória, e SHALL invalidar automaticamente a aprovação se o rascunho for editado posteriormente. [fontes: `keel/features/CRM-001-mapear-processo-atual/requirements.md`, R4 e AC-1.5; `keel/features/CRM-050-rascunho-de-proposta/requirements.md`, R3 e “Out of scope”; decisão Q3 em 2026-12-01]

- AC-2.1 GIVEN um rascunho pendente de aprovação WHEN o vendedor responsável tentar emitir diretamente na API THEN o servidor retorna `400` e nenhuma versão emitida é criada.
- AC-2.2 GIVEN um rascunho pendente de aprovação WHEN um vendedor sem perfil gerencial tentar aprovar diretamente na API THEN o servidor retorna `403` e mantém a pendência.
- AC-2.3 GIVEN um rascunho pendente de aprovação WHEN um gerente comercial tentar aprovar ou recusar sem observação THEN o servidor retorna `400`; ao informar observação válida, a decisão fica registrada com autor, data e observação e libera a emissão quando aprovada.
- AC-2.4 GIVEN um rascunho aprovado por um gerente comercial WHEN o rascunho for editado mantendo um item abaixo do piso THEN a aprovação anterior é invalidada e uma nova aprovação gerencial volta a ser exigida antes de emitir.

R3. WHEN o responsável ou a gerência comercial emitir um rascunho válido, sem bloqueio de aprovação e com dados do emitente configurados THE CRM SHALL gerar uma nova versão sequencial imutável (`v1`, `v2`, ...) com identificador público único, congelando snapshot completo do emitente, cliente, oportunidade, itens, valores, condições, validade, idioma, aprovação, autor e horário de emissão, e impedir duplicação acidental em reenvio repetido. [fontes: `docs/Roteiro de trabalho - MVP Comercial.md`, Chat 7; `docs/MVP Comercial - Escopo e Fluxo.md`, “Fluxo mínimo de ponta a ponta”, passo 5 e “Regras observáveis”, itens 5 e 6; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md`, §4 regra 1]

- AC-3.1 GIVEN um rascunho pronto para emissão e `configuracoes_empresa` cadastrada WHEN o responsável emitir a proposta THEN é criada a versão `v1` com identificador público único, autor e data de emissão; se `configuracoes_empresa` não existir, o servidor retorna `400` com mensagem explícita.
- AC-3.2 GIVEN uma proposta já emitida em `v1` WHEN o cadastro do cliente, a configuração do emitente, o catálogo de produtos ou o rascunho forem alterados e uma nova emissão (`v2`) for gerada THEN consultar ou baixar `v1` continua retornando exatamente os dados, itens e valores originais de `v1`, enquanto `v2` exibe os dados atualizados.
- AC-3.3 GIVEN uma requisição de emissão repetida com a mesma chave de idempotência para a proposta WHEN reenviada ao servidor THEN o sistema retorna a versão já emitida sem criar duplicata.

R4. WHEN um usuário autorizado do Comercial (ou master global) solicitar o PDF de uma versão emitida THE CRM SHALL gerar e retornar `application/pdf` em layout corporativo limpo correspondente exclusivamente ao snapshot imutável daquela versão, com rótulos traduzidos para o idioma selecionado (`PT`, `EN` ou `ES`) preservando os textos digitados pelo vendedor. [fontes: `docs/Roteiro de trabalho - MVP Comercial.md`, Chat 7; `docs/MVP Comercial - Escopo e Fluxo.md`, “Regras observáveis”, itens 5 e 7; `keel/features/CRM-001-mapear-processo-atual/requirements.md`, R6; decisões Q1 e Q4 em 2026-12-01]

- AC-4.1 GIVEN a versão `v1` emitida em `EN` WHEN um usuário ativo de `VENDAS` baixar o PDF de `v1` THEN a resposta retorna `200` com `Content-Type: application/pdf`, assinatura `%PDF-`, rótulos em inglês e os valores, identificador, versão, emitente e destinatário congelados de `v1`.
- AC-4.2 GIVEN a versão `v1` emitida WHEN um usuário não autenticado ou `ADM` comum tentar baixar o PDF diretamente na API THEN o servidor retorna `401` ou `403`.

R5. WHEN o responsável ou a gerência comercial registrar o envio manual de uma versão emitida THE CRM SHALL persistir data, canal, autor e observação opcional vinculados à versão e refletir o evento no histórico consultável da oportunidade, mantendo o avanço de etapa no Kanban manual. [fontes: `docs/Roteiro de trabalho - MVP Comercial.md`, Chat 7; `docs/MVP Comercial - Escopo e Fluxo.md`, “Fluxo mínimo de ponta a ponta”, passo 5; decisão Q5 em 2026-12-01]

- AC-5.1 GIVEN uma versão emitida `v1` WHEN o responsável registrar envio manual com data e canal válidos THEN o envio fica salvo na versão, aparece na linha do tempo da oportunidade após recarregar e não altera automaticamente a etapa da oportunidade no Kanban.
- AC-5.2 GIVEN uma versão inexistente ou dados de envio inválidos (canal inválido ou data ausente) WHEN o usuário tentar registrar envio THEN o servidor rejeita a operação (`404` ou `400`).

R6. WHEN o responsável ou a gerência comercial registrar o resultado comercial (`Pending`, `Accepted`, `Rejected`) de uma versão emitida THE CRM SHALL persistir o resultado, autor, data e observação vinculados à versão e refletir o evento na linha do tempo da oportunidade, sem acionar Financeiro, criar Invoice ou reservar estoque. [fontes: `docs/Roteiro de trabalho - MVP Comercial.md`, Chat 7; `docs/MVP Comercial - Escopo e Fluxo.md`, “Fluxo mínimo de ponta a ponta”, passo 6 e “Dados mínimos propostos por etapa”]

- AC-6.1 GIVEN uma versão emitida WHEN o responsável registrar resultado como `Accepted` ou `Rejected` com observação THEN o resultado persiste na versão e fica consultável na oportunidade e em sua linha do tempo.
- AC-6.2 GIVEN uma proposta marcada como `Accepted` WHEN o resultado for salvo ou a oportunidade avançar para `Won` (`Fechado/Ganho`) THEN nenhum registro financeiro, cobrança ou ordem logística é criado.

R7. THE CRM SHALL manter a carteira e as versões emitidas consultáveis pelo Comercial (`VENDAS` e master global) e reservar emissão, registro de envio e registro de resultado ao vendedor responsável pela proposta e à gerência comercial (além do master global). [fontes: `keel/features/CRM-001-mapear-processo-atual/requirements.md`, R3; `keel/features/CRM-050-rascunho-de-proposta/requirements.md`, R5; `docs/MVP Comercial - Escopo e Fluxo.md`, “Regras observáveis”, item 7]

- AC-7.1 GIVEN uma proposta sob responsabilidade do vendedor A WHEN o vendedor B (sem perfil gerencial) consultar versões/PDF e tentar emitir, registrar envio ou registrar resultado diretamente na API THEN a consulta e o download do PDF são permitidos e as operações de escrita retornam `403`.

R8. THE CRM SHALL permitir a consulta dos dados da empresa emitente (`core.configuracoes_empresa`) aos usuários autorizados e reservar o cadastro e a edição ao perfil administrativo (`ADM`/`ADMINISTRATIVO` e master global), inclusive via interface web. [fontes: `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md`, §3 Bloco A; `keel/backlog.md`, CRM-046; decisão Q1 em 2026-12-01]

- AC-8.1 GIVEN um usuário `ADM`/`ADMINISTRATIVO` ou master global WHEN ele salvar os dados da empresa emitente (razão social obrigatória e demais campos opcionais válidos) THEN os dados ficam persistidos em `core.configuracoes_empresa` e disponíveis na emissão de propostas.
- AC-8.2 GIVEN um usuário `VENDAS` (vendedor ou gerente comercial sem master global) WHEN ele tentar alterar `configuracoes_empresa` diretamente na API THEN o servidor retorna `403` e preserva o cadastro.

## Obrigações explícitas

- Casos de borda: emissão simultânea do mesmo rascunho; alteração de catálogo, cadastro do cliente ou `configuracoes_empresa` após emissão de `v1`; edição de rascunho após aprovação gerencial; tentativa de emissão sem `configuracoes_empresa` cadastrada.
- Invariantes: versões emitidas (`ProposalVersion`) e eventos de acompanhamento (`ProposalTrackingEvent`) são append-only/imutáveis (protegidos em `CrmDbContext.EnsureAppendOnlyCollections()`); moeda fixa em `USD`; cálculos em `decimal` no servidor; nunca buscar URLs externas de logo no servidor ao renderizar PDF.
- Comportamento existente que não muda: rascunhos de `CRM-050`, catálogo comercial, pipeline/Kanban (`CRM-008`–`CRM-012`), cadastro de clientes (`CRM-007`) e políticas de autenticação/CSRF/autorização (`CRM-005`/`CRM-006`).
- Erros e respostas: `400` para dados inválidos ou pré-condição de negócio não atendida, `401` sem autenticação, `403` sem permissão/titularidade, `404` para recurso inexistente, `409` para conflito de revisão otimista ou emissão concorrente.

## Perguntas e premissas

Nenhuma pergunta em aberto. Decisões confirmadas pelo usuário em 2026-12-01:
- Q1: Layout corporativo limpo padrão usando `core.configuracoes_empresa` + tela de cadastro/edição do emitente para `ADM` e master global.
- Q2: Desconto em valor fixo (USD) + Frete (USD), com `Total = Subtotal - Desconto + Frete` (`0 ≤ Desconto ≤ Subtotal`, `Frete ≥ 0`).
- Q3: Observação obrigatória na decisão do gerente e invalidação automática da aprovação se o rascunho for editado depois.
- Q4: Seleção de idioma (`PT`, `EN`, `ES`) para rótulos fixos do PDF, mantendo os textos digitados pelo vendedor.
- Q5: Registro manual de envio persistido na versão e na linha do tempo da oportunidade, mantendo o avanço no Kanban manual.

## Conflitos entre fontes

- `docs/STACK Tecnologico - CRM Renaissance.md` (§2.3) sugere Python/FastAPI + WeasyPrint para PDFs; a implementação atual é ASP.NET Core .NET 10 com fronteira de Vendas/Comercial independente (`keel/product.md`, “Direção técnica proposta”). A geração de PDF desta história roda diretamente na aplicação .NET atual sem dependência externa ou serviço Python separado.
- `docs/PRD Corporativo - CRM Renaissance.md` (§4.1) descreve emissão de Invoice final com reserva de estoque; `docs/MVP Comercial - Escopo e Fluxo.md` e `CRM-001` definem proposta comercial do MVP como cotação sem impacto em estoque ou Financeiro. Prevalece a decisão do MVP Comercial.

## Alterações após confirmação

- Não aplicável.
