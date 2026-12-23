# CRM-047 — Preparar implantação isolada da Prime Beauty

Fonte: `keel/backlog.md` (CRM-047, decisão D10), Issue #7 (`https://github.com/Carmunra/CRM-V1/issues/7`), confirmação do usuário em 2026-12-23 · Nível: standard
Status: rascunho

## História original

> Preparar implantação Prime Beauty com dados isolados: Uma segunda instância/configuração exibe marca e emitente corretos, sem acessar dados da primeira.

## Objetivo

Provisionar um projeto isolado **`prime-beauty-crm`** no Railway (com banco PostgreSQL próprio e serviço conectado ao repositório `Carmunra/CRM-V1`), configurado com a identidade da **Prime Beauty**, e documentar o guia de operação/variáveis no repositório para que a prospecção comece imediatamente sem qualquer compartilhamento de dados com a instância `renaissance-crm`.

## Fora do escopo

- Provisionamento de `evolution-api` (WhatsApp) na primeira etapa (pode ser adicionado depois sem impacto).
- Importação em massa de catálogo ou leads antigos (serão cadastrados diretamente na interface após o primeiro login).
- Configuração de domínio customizado externo (usaremos o domínio `*.up.railway.app` gerado pelo Railway inicialmente).

## Regras e critérios de aceite

R1. WHEN o projeto `prime-beauty-crm` é provisionado no Railway THE infraestrutura SHALL possuir um serviço PostgreSQL exclusivo e um serviço de API (`prime-beauty-crm-api`) conectado à branch `main` de `Carmunra/CRM-V1`, sem referenciar o banco ou variáveis da instância `renaissance-crm`. [fonte: `keel/backlog.md` CRM-047, D10]

- AC-1.1 GIVEN o projeto `prime-beauty-crm` criado no Railway WHEN os serviços são listados THEN existem `Postgres` e `prime-beauty-crm-api` no ambiente `production` com `DATABASE_URL` apontando exclusivamente para o `Postgres` deste projeto.

R2. WHEN o serviço `prime-beauty-crm-api` é publicado com as variáveis `Branding__*`, `Database__AutoMigrate=true`, `Auth__JwtSigningKey` exclusiva, `AllowedHosts` restrito ao domínio público e `BootstrapAdmin__*` THE instância SHALL subir saudável, aplicar migrações automaticamente e exibir a identidade **Prime Beauty**. [fonte: `keel/backlog.md` CRM-046/047; `README.md`]

- AC-2.1 GIVEN o deploy concluído com status `SUCCESS` WHEN `GET /api/health` e `GET /api/branding` são consultados no domínio público THEN retornam HTTP 200 com `"Prime Beauty CRM"` e `brandName = "Prime Beauty"`, sem expor dados sensíveis.
- AC-2.2 GIVEN o primeiro boot com `BootstrapAdmin__*` WHEN o usuário acessa a tela de login THEN consegue autenticar com a conta administrativa inicial em banco vazio isolado.

R3. WHEN as instruções de implantação de novas marcas/instâncias são consultadas no repositório THE documentação SHALL descrever todas as variáveis `Branding__*` e o roteiro de instância separada sem incluir segredos ou senhas no Git. [fonte: `README.md`; `keel/product.md` princípio 5]

- AC-3.1 GIVEN o arquivo `docs/Implantacao - Instancia Separada (Prime Beauty).md` commitado na `main` WHEN inspecionado THEN contém o checklist completo de variáveis e pós-deploy, com zero credenciais reais versionadas.

## Obrigações explícitas

- Casos de borda: `AllowedHosts` deve incluir exatamente o domínio público gerado pelo Railway (sem wildcard `*`); `Auth__JwtSigningKey` deve ser gerada aleatoriamente (>= 32 bytes) e distinta da instância Renaissance.
- Invariantes: zero credenciais, tokens ou senhas no Git; isolamento total de banco de dados entre `renaissance-crm` e `prime-beauty-crm`.
- Comportamento existente que não muda: o projeto `renaissance-crm` no Railway não é alterado em nenhum momento.
- Erros e respostas: se o deploy falhar no Railway, inspecionar logs de build/runtime antes de declarar concluído.

## Perguntas e premissas

- Nenhuma pergunta em aberto. Conta Master inicial: `Jonathan Dantas` (`jonathan.oliveira.da@gmail.com`, senha forte gerada exclusivamente nas variáveis do Railway). Contexto de IA e tagline iniciais: `"B2B wholesale cosmetics and aesthetics export"` e `"Wholesale CRM"` (ajustáveis depois por variável de ambiente no Railway).

## Conflitos entre fontes

- Nenhum.

## Alterações após confirmação

- Nenhuma.
