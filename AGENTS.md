# CRM Renaissance — instruções para Codex

Leia `keel/product.md` antes de trabalhar em uma história. Os documentos em `docs/` são as fontes detalhadas; cite arquivo e seção quando transformar uma regra em requisito.

## Fluxo por história

1. Crie uma pasta `keel/features/<ID>-<slug>/` com `requirements.md` a partir do modelo. Histórias triviais podem registrar os critérios diretamente em `tasks.md`.
2. Consulte `node keel/bin/flow.mjs status <pasta>` no início e antes de escrever código. Não avance com perguntas abertas nem com aprovações vencidas.
3. Para histórias comuns, obtenha confirmação explícita dos requisitos. Use `approve <pasta> requirements <nome>` somente depois da confirmação do usuário. Uma alteração no documento invalida a aprovação pelo hash.
4. Para mudança de contrato, dados, dependência ou segurança, inclua `design.md` e obtenha confirmação junto com as tarefas. Planeje tarefas pequenas, com arquivos, critério de aceite, teste e comando de verificação.
5. Use `approve <pasta> tasks <nome>` após a confirmação explícita das tarefas. Execute uma tarefa por vez: teste que falha, código, teste que passa, revisão do diff e registro da evidência em `tasks.md`.
6. Antes de cada commit, apresente o diff exato e peça aprovação explícita. Não faça commit automático.

O script é um controle verificável de documentos, não um hook do Codex: ele não consegue impedir toda edição de código. Respeite o resultado do `status`. A instrução direta do usuário prevalece quando ele alterar o processo.

## Convenções deste projeto

- Responda em português e preserve os nomes dos módulos de negócio dos documentos.
- Não trate o stack descrito em `docs/STACK Tecnologico - CRM Renaissance.md` como código já implementado.
- Não invente requisitos, decisões regulatórias nem resultado de testes; marque dúvidas no documento.
- Mantenha lógica de negócio fora de handlers e componentes de interface; valide permissões e mudanças de estado no servidor.
- Os comandos de build e teste do CRM estão em `README.md`, seção “Compilar e testar”. Registre resultados reais; verificações não executadas devem constar como `não disponível`, nunca como `aprovado`.
