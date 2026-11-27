# CRM-005 - Autenticação e contas de usuário

Fonte: `keel/backlog.md`, CRM-005; `docs/PRD Corporativo - CRM Renaissance.md`, seção 2; `docs/DER - Arquitetura e Modelagem de Dados - CRM Renaissance.md`, seção 3, Bloco A; `docs/STACK Tecnologico - CRM Renaissance.md`, seção 2.2. Nível: with-design.
Status: aprovado para esta implementação; registro em `state.json` mantido pelo Codex após confirmação em conversa.

## História original

> Autenticar usuários e administrar contas ativas. Usuário ativo entra; credencial inválida ou conta inativa não acessa áreas protegidas. Dependência: CRM-004.

## Objetivo

Permitir que usuários do MVP comercial e administrativo se autentiquem na API existente usando contas registradas em `core.usuarios`, e que a API reconheça a identidade autenticada. O escopo desta história define autenticação e ciclo de vida mínimo das contas; a autorização por módulo e endpoint é detalhada em CRM-006.

## Fora do escopo

- Auto cadastro público, recuperação de senha por e-mail, MFA, SSO e federação de identidade.
- Autorização departamental em endpoints de negócio (CRM-006).
- Acesso aos módulos RH, Jurídico, Financeiro e Logística nesta primeira versão comercial.
- Seed de usuário ou senha fixa no código, configuração, migração ou ambiente compartilhado.

## Regras e critérios de aceite

R1. A API autentica uma conta existente usando e-mail e senha; senha incorreta, usuário inexistente e conta inativa não recebem uma identidade autenticada. [fonte: `keel/backlog.md`, CRM-005; PRD, seção 2]

R2. Senhas persistidas são verificadas por hash de senha apropriado; texto puro não é salvo, retornado nem registrado em log. [fonte: DER, seção 3, Bloco A (`senha_hash`); decisão de segurança proposta]

R3. A identidade autenticada carrega identificador, departamento e perfil provenientes da conta persistida. O cliente não pode escolher ou alterar departamento ou perfil. Departamentos iniciais: `VENDAS` e `ADM`; perfis permitidos: Comercial e Gerente Comercial em VENDAS, Administrativo em ADM. [fonte: DER, seção 3, Bloco A (`departamento`); escopo: `docs/MVP Comercial - Escopo e Fluxo.md`]

R4. Contas inativas deixam de autenticar; nenhuma conta ou credencial administrativa padrão é criada automaticamente. [fonte: backlog, CRM-005; DER, seção 3, Bloco A (`ativo`); restrição de segurança]

R5. O primeiro ADM é provisionado por comando local de uso único, disponível somente quando ainda não há usuários; a senha é solicitada sem eco. Essa conta inicial recebe a marca persistida de master global. Usuários ADM autenticados podem criar, editar e desativar contas pela API administrativa, mas não podem conceder, remover ou transferir a marca de master. A API permite somente combinações departamento/perfil válidas. [decisão registrada em conversa, 2026-11-26 e esclarecimento do usuário, 2026-11-27]

R6. JWT é transportado em cookie HttpOnly com proteção CSRF e expira em 8 horas; requisições autenticadas confirmam que a conta permanece ativa. [decisão registrada em conversa, 2026-11-26]

R7. A conta inicial master global é autorizada por todas as policies de áreas já implementadas, independentemente de departamento/perfil. A marca vem do registro persistido e não pode ser enviada ou alterada pelo cliente. Áreas ainda não implementadas continuam indisponíveis até que suas histórias sejam entregues. Todas as demais contas e regras de acesso permanecem inalteradas. [esclarecimento do usuário, 2026-11-27]

- AC-1.1 GIVEN conta ativa com credencial válida WHEN autentica THEN recebe credencial de sessão utilizável pela API.
- AC-1.2 GIVEN senha incorreta ou e-mail inexistente WHEN autentica THEN recebe falha sem revelar qual campo estava incorreto.
- AC-1.3 GIVEN conta inativa WHEN autentica THEN recebe falha e não recebe credencial de sessão.
- AC-1.4 GIVEN senha registrada WHEN inspeciono o banco e logs WHEN a senha foi criada/autenticada THEN apenas hash/verificação segura está presente, nunca senha em texto puro.
- AC-1.5 GIVEN nenhuma configuração de chave válida WHEN inicializo a API THEN startup falha de forma segura sem emitir tokens com chave padrão.
- AC-1.6 GIVEN primeiro bootstrap WHEN executo o comando local THEN uma única conta ADM é criada e a senha não aparece na tela, linha de comando ou logs.
- AC-1.7 GIVEN cookie JWT válido WHEN faço requisição sem token CSRF válido ou após 8 horas THEN a API rejeita a requisição; conta desativada perde acesso nas próximas requisições.
- AC-1.8 GIVEN a conta inicial master global WHEN acessa uma área implementada THEN a API autoriza conforme a marca persistida; GIVEN outra conta WHEN tenta alegar ou enviar marca de master THEN a API ignora a alegação e mantém as policies normais.

## Obrigações explícitas

- Casos de borda: conta inexistente/inativa; credencial inválida; e-mail com diferenças de caixa/espaços; token ausente, inválido ou expirado; chave de assinatura ausente.
- Invariantes: departamento e status são lidos do banco; nenhuma identidade vem de cabeçalho fornecido pelo cliente; falhas de autenticação não confirmam a existência do e-mail.
- Comportamento existente que não muda: `/api/health` e `/api/ready` permanecem públicos para saúde/readiness; rotas protegidas exigem identidade.
- Erros e respostas: resposta de login inválido é genérica; nenhum hash, senha ou chave é retornado ou logado.

## Decisões confirmadas

- Perfis de conta iniciais: VENDAS e ADM; não haverá conta ativa de outros departamentos nesta primeira versão comercial.
- ADM pode administrar contas pela API; a primeira conta ADM será criada por comando local, de uso único e com leitura segura da senha.
- A primeira conta ADM é a única master global nesta entrega. A marca é persistida, emitida em claim somente após autenticação e não pode ser alterada pelas operações normais de contas. Todas as outras contas mantêm departamento, perfil e permissões atuais.
- Sessão: JWT em cookie HttpOnly, proteção CSRF, validade de 8 horas e validação de conta ativa nas requisições autenticadas.
- Requisitos, design e tarefas foram aprovados em conversa em 2026-11-26; registro Keel mantido pelo Codex.

## Conflitos entre fontes

- O PRD, seção 2, lista seis perfis departamentais; para o recorte comercial inicial ficam habilitados somente `VENDAS` e `ADM`, conforme confirmação do usuário.
- A proposta de stack, seção 2.2, indica JWT e policies; o código atual é uma API ASP.NET Core .NET 10 com usuário persistido, mas sem autenticação. JWT é direção documental, não implementação existente.





