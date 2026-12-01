# CRM-010 - Pausar ou encerrar oportunidades

Fonte: backlog CRM-010; PRD seção 4.1, etapas de saída; DER seção 3, Bloco C; UX seção 2, Tela 1; MVP Comercial, regras 2-3. Nível: with-design.
Status: rascunho; nenhuma aprovação registrada.

## História original

> Pausar/encerrar oportunidade com campos obrigatórios. Pausa exige follow-up; encerramento exige motivo; dados ficam consultáveis.

## Objetivo e limites

Registrar pausa recuperável com follow-up e encerramento com motivo, preservando histórico. Fora: notificações automáticas e reabertura não definida.

## Regras e critérios de aceite

R1. Pausar exige data de follow-up igual ou posterior à data local atual e feedback da ação. Estado, dados e evento são atômicos. [PRD seção 4.1, “Contato Pausado”; confirmação do usuário em 2026-11-27]
R2. Encerrar exige motivo em texto livre e feedback; estado e evento são atômicos. O encerramento é terminal. [PRD seção 4.1, “Contato Encerrado”; confirmação do usuário em 2026-11-27]
R3. Pausada pode retornar a uma etapa ativa por comando explícito; dados da pausa e histórico anterior são preservados. Contato pode ser registrado após pausa, mas não após encerramento. [confirmação do usuário em 2026-11-27]
R4. Dados ficam consultáveis no detalhe após nova requisição. API valida transição/campos; entrada inválida não grava parcialmente. [backlog CRM-010; UX Tela 1; PRD seção 2]

- AC-1.1 GIVEN pausa sem follow-up/feedback WHEN envia THEN servidor rejeita sem mudar estado.
- AC-1.2 GIVEN pausa válida WHEN consulta novamente THEN status, data e histórico aparecem.
- AC-1.3 GIVEN encerramento sem motivo/feedback WHEN envia THEN servidor rejeita sem mudar estado.
- AC-1.4 GIVEN encerramento válido WHEN consulta novamente THEN motivo e histórico aparecem.

## Obrigações explícitas

- Casos de borda: data passada, campo vazio, repetição, estado terminal, fuso/data.
- Invariantes: escrita e evento atômicos; histórico preservado e imutável.
- Comportamento existente que não muda: auth/policies e eventos de CRM-009.
- Erros: informar campo obrigatório e rejeitar no servidor.

## Perguntas e premissas

- Decisões confirmadas pelo usuário em 2026-11-27: follow-up pode ser hoje; pausa pode ser retomada preservando o histórico; motivo de perda é texto livre; feedback da pausa/encerramento será evento próprio na timeline; contato não é permitido após encerramento.

## Conflitos entre fontes

- PRD exige feedback em pausa/encerramento; o usuário confirmou evento próprio na timeline.

## Alterações após confirmação

- Nenhuma.
