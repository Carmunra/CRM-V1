# Fluxo Keel adaptado ao Codex

Esta é uma adaptação local do processo descrito em [Koohra/keel](https://github.com/Koohra/keel), licenciada sob MIT. Não é o plugin original e não instala comandos `/keel:*` nem hooks do Claude Code.

## Começar

No PowerShell, na raiz deste projeto:

```powershell
node keel/bin/flow.mjs init CRM-1 primeiro-fluxo standard
node keel/bin/flow.mjs status CRM-1-primeiro-fluxo
```

Preencha `requirements.md` com a história original, fontes, regras e critérios observáveis. Após confirmar o documento com o usuário, registre:

```powershell
node keel/bin/flow.mjs approve CRM-1-primeiro-fluxo requirements "Codex após confirmação explícita"
```

Preencha `tasks.md` com tarefas pequenas e comandos de teste reais, confirme com o usuário e registre:

```powershell
node keel/bin/flow.mjs approve CRM-1-primeiro-fluxo tasks "Codex após confirmação explícita"
node keel/bin/flow.mjs ready CRM-1-primeiro-fluxo
```

Use `with-design` em `init` quando houver mudança de contrato, dados, dependência ou segurança. Nesse caso, crie também o design entre requisitos e tarefas. Use `trivial` apenas para uma mudança pequena e localizada, com critérios escritos nas tarefas.

Se um documento aprovado mudar, `ready` falha até a nova confirmação. O script não verifica a identidade de quem aprovou; registre `approve` somente após aprovação real. Ele também não bloqueia as ferramentas do Codex: `AGENTS.md` orienta o agente a consultar o estado antes de editar. O registro de RED/GREEN, revisão e autorização de commit fica em `tasks.md` e na conversa.

Verifique o mecanismo: `node --test keel/tests/*.test.mjs`.
