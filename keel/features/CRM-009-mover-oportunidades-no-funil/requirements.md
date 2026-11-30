# CRM-009 - Mover oportunidades pelo funil

Fonte: `keel/backlog.md`, CRM-009; `docs/PRD Corporativo - CRM Renaissance.md`, seção 4.1, “Etapas da Pipeline”; UX seção 2, Tela 1; MVP Comercial, “Regras observáveis para o primeiro uso”. Nível: with-design.
Status: rascunho; nenhuma aprovação registrada.

## História original

> Mover oportunidades pelo funil. Etapas ativas persistem e o quadro mostra a etapa atual após recarregar.

## Objetivo e limites

VENDAS acompanha avanço comercial e histórico de transições. Fora: pausa/encerramento (CRM-010), Invoice, automações e relatórios exportáveis.

## Regras e critérios de aceite

R1. Etapas ativas: Prospecção, Abordagem, Conversa, Proposta Enviada, Negociação e Fechado/Ganho. [PRD seção 4.1; UX Tela 1]
R2. VENDAS pode mover somente para uma etapa ativa adjacente, sem pular etapas. Fechado/Ganho e Encerrado são terminais; Pausado pode voltar à etapa ativa anterior por comando explícito, preservando a pausa no histórico. [confirmação do usuário em 2026-11-27]
R3. Mudança válida grava etapa anterior/nova, autor e horário no servidor em conjunto com o estado; o quadro reflete a API após reload. Histórico é append-only. [MVP Comercial, regra 2; backlog CRM-009]
R4. API impõe autenticação/autorização e valida transição. [PRD seção 2; CRM-006]

- AC-1.1 GIVEN oportunidade ativa WHEN usuário autorizado move etapa THEN estado e evento persistem com autor/hora.
- AC-1.2 GIVEN quadro recarregado WHEN consulta API THEN card aparece na etapa salva.
- AC-1.3 GIVEN etapa inválida ou oportunidade inexistente WHEN move THEN servidor rejeita sem escrita.
- AC-1.4 GIVEN evento criado WHEN tenta editar/apagar THEN operação é recusada.

## Obrigações explícitas

- Casos de borda: mesma etapa, etapa desconhecida, concorrência e estado pausado/encerrado.
- Invariantes: estado e evento atômicos; histórico append-only; UI não é autoridade.
- Comportamento existente que não muda: policies, sessão e CRUD de clientes.
- Erros: rejeitar transição inválida sem alterar estado.

## Perguntas e premissas

- Decisões confirmadas pelo usuário em 2026-11-27: mover somente para etapas adjacentes; Fechado/Ganho e Encerrado terminais; Pausado pode retomar a etapa ativa anterior por operação explícita, sem apagar histórico.

## Conflitos entre fontes

- PRD define a ordem; o usuário confirmou movimento adjacente e regras terminais/retomada acima.

## Alterações após confirmação

- Nenhuma.
