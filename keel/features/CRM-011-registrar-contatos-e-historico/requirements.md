# CRM-011 - Registrar contatos e histórico imutável

Fonte: backlog CRM-011; PRD seção 4.1, “Histórico de Feedbacks” e RN-V03; DER seção 3, Bloco C e seção 4, regra 5; UX seção 2, Tela 1. Nível: with-design.
Status: rascunho; nenhuma aprovação registrada.

## História original

> Registrar contatos e feedback imutável. Interação exibe canal, texto, autor e data em ordem cronológica; não há exclusão após envio.

## Objetivo e limites

Registrar tentativa/retorno na timeline da oportunidade. Fora: envio automático, edição/exclusão, relatórios exportáveis.

## Regras e critérios de aceite

R1. API grava canal, texto simples, oportunidade, autor da sessão e horário do servidor. [DER seção 3, Bloco C; UX Tela 1; confirmação do usuário em 2026-11-27]
R2. Canais: E-mail, Telefone, WhatsApp, LinkedIn, Reunião e Outros. [DER seção 3, Bloco C]
R3. Timeline cronológica mostra contatos e mudanças de etapa com autor/hora. [UX Tela 1; MVP Comercial, regra 2]
R4. Registro enviado é append-only e protegido por policy no servidor. Pode-se registrar interação em oportunidade ativa ou pausada, mas não após encerramento. [PRD RN-V03; DER seção 4, regra 5; confirmação do usuário em 2026-11-27]

- AC-1.1 GIVEN dados válidos WHEN registra contato THEN timeline mostra canal, texto, autor e hora.
- AC-1.2 GIVEN consulta após salvar THEN contato persiste e aparece em ordem.
- AC-1.3 GIVEN tentativa de editar/apagar THEN servidor impede e mantém registro.
- AC-1.4 GIVEN canal/texto inválidos ou falta de acesso THEN rejeita sem gravar.

## Obrigações explícitas

- Casos de borda: timestamp igual, texto longo, canal inválido, oportunidade terminal, timezone.
- Invariantes: autor e hora derivados do servidor; FK válida; histórico append-only.
- Comportamento existente que não muda: CSRF, policies e audit logs existentes.
- Erros: validação de campo; 401/403; nenhum dado de terceiros exposto.

## Perguntas e premissas

- Decisões confirmadas pelo usuário em 2026-11-27: texto simples; contato permitido em oportunidade pausada e vedado após encerramento; feedback de pausa/encerramento é evento de timeline separado da interação; timeline compõe registros tipados.

## Conflitos entre fontes

- UX pede timeline unificada; DER descreve tabela de interações. Eventos tipados separados serão compostos na leitura, conforme confirmado.

## Alterações após confirmação

- Nenhuma.
