# CRM-012 - Filtrar pipeline e consultar detalhes

Fonte: backlog CRM-012; `docs/Arquitetura de Telas - UX-UI - CRM Renaissance.md`, seção 2, Tela 1, itens 1.1-1.3; `docs/MVP Comercial - Escopo e Fluxo.md`, regras observáveis 1-3. Nível: with-design.
Status: rascunho; nenhuma aprovação registrada.

## História original

> Filtrar pipeline por cliente, país, período e status e consultar detalhes do card.

## Objetivo e limites

Localizar oportunidade e consultar cliente, etapa, timeline e metadata de pausa/encerramento. Fora: reports e indicadores. Não exibir valor/Invoice sem fonte de dados aprovada no MVP.

## Regras e critérios de aceite

R1. API filtra por cliente, país, período de criação e etapa da oportunidade com validação server-side. [UX Tela 1, item 1.1; confirmação do usuário em 2026-11-27]
R2. Detalhe mostra cliente, oportunidade, responsável, etapa, timeline, follow-up se pausada e motivo se encerrada. [UX Tela 1, itens 1.2-1.3; PRD seção 4.1]
R3. Reload/reabertura consulta valores persistidos e respeita autorização. [backlog CRM-012; PRD seção 2]
R4. Feedback é renderizado como texto, nunca HTML executável.

- AC-1.1 GIVEN filtros válidos WHEN consulta THEN somente cards correspondentes aparecem.
- AC-1.2 GIVEN card WHEN abre detalhe THEN campos e timeline correspondentes aparecem.
- AC-1.3 GIVEN parâmetros inválidos ou sem acesso WHEN consulta THEN API rejeita.
- AC-1.4 GIVEN nova consulta após mudança de estado/contato THEN detalhe reflete o banco sem duplicação.

## Obrigações explícitas

- Casos de borda: país vazio, datas invertidas, status inválido, conjunto vazio, paginação, timestamps iguais.
- Invariantes: filtros não alteram dados; policy é aplicada na API; timeline ordenada.
- Comportamento existente que não muda: clientes, sessão e registros comerciais.
- Erros: parâmetros inválidos explícitos; UI vazia/erro previsível.

## Perguntas e premissas

- Decisões confirmadas pelo usuário em 2026-11-27: período filtra data de criação; status significa etapa da oportunidade; pipeline é compartilhado por VENDAS.
- UX pede valor estimado/Invoice; MVP não definiu origem de valor nem incluiu Invoice. Omitir até decisão.

## Conflitos entre fontes

- UX prevê valor/Invoice no card, mas MVP exclui Invoice. Campo fica fora desta entrega até existir fonte de dados aprovada.

## Alterações após confirmação

- Nenhuma.
