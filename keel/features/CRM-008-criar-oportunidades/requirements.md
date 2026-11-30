# CRM-008 - Criar oportunidades ligadas a clientes

Fonte: `keel/backlog.md`, CRM-008; `docs/MVP Comercial - Escopo e Fluxo.md`, “Fluxo mínimo de ponta a ponta” e “Dados mínimos propostos por etapa”; PRD seção 4.1; DER seção 3, Bloco C; UX seção 2, Tela 1. Nível: with-design.
Status: rascunho; nenhuma aprovação registrada.

## História original

> Criar oportunidade ligada ao cliente. Uma oportunidade recém-criada aparece em Prospecção para o vendedor responsável.

## Objetivo e limites

Permitir ao Comercial criar oportunidade associada a cliente existente e consultá-la no funil. Cliente e oportunidade têm IDs próprios. [MVP Comercial, “Fluxo mínimo de ponta a ponta”]. Fora: criação simultânea de cliente, propostas/Invoices, estoque, integração externa.

## Regras e critérios de aceite

R1. Usuário autorizado de VENDAS cria oportunidade somente para cliente existente. [DER, seção 3, Bloco C; PRD seção 2]
R2. Campos obrigatórios: cliente, título/necessidade e responsável; país de destino opcional. [MVP Comercial, “Dados mínimos propostos por etapa”; confirmação do usuário em 2026-11-27]
R3. Responsável inicial herda o responsável pelo cliente. VENDAS compartilha leitura e edição de oportunidades; master pode atribuir vendedor ativo. [CRM-007, R3/AC-1.7; confirmação do usuário em 2026-11-27]
R4. Nova oportunidade começa em Prospecção e aparece no quadro após salvar. [backlog CRM-008; UX, Tela 1]
R5. API valida cliente, responsável e autorização; criação inválida não persiste parcialmente. [CRM-006; PRD seção 2]

- AC-1.1 GIVEN cliente existente WHEN usuário autorizado cria oportunidade válida THEN API retorna ID/Prospecção e card aparece após nova consulta.
- AC-1.2 GIVEN cliente/responsável inexistente ou campo inválido WHEN cria THEN servidor rejeita sem gravar.
- AC-1.3 GIVEN anônimo ou perfil sem acesso WHEN chama API THEN recebe 401/403.
- AC-1.4 GIVEN oportunidade salva WHEN recarrega o quadro THEN card e associação persistem.

## Obrigações explícitas

- Casos de borda: cliente Lead/Customer, responsável inativo/não VENDAS, cliente sem país, mais de uma oportunidade por cliente.
- Invariantes: FK para cliente/usuário e etapa inicial válida.
- Comportamento existente que não muda: clientes, autenticação, CSRF e policies de CRM-006/007.
- Erros: validação explícita, sem escrita parcial ou exposição não autorizada.

## Perguntas e premissas

- Decisões confirmadas pelo usuário em 2026-11-27: responsável herdado do cliente; VENDAS compartilha acesso; master pode atribuir vendedor ativo; título/necessidade obrigatório; país opcional; múltiplas oportunidades por cliente.

## Conflitos entre fontes

- PRD/DER não especificam título/necessidade; MVP Comercial o propõe e o usuário confirmou o campo.

## Alterações após confirmação

- Nenhuma.
