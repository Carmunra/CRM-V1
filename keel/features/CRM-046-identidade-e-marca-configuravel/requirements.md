# CRM-046 — Configurar identidade e marca sem código fixo

Fonte: `keel/backlog.md` (CRM-046, decisão D10), `keel/product.md` ("Visão"), Issue #6 (`https://github.com/Carmunra/CRM-V1/issues/6`), confirmação do usuário em 2026-12-23 · Nível: with-design
Status: rascunho

## História original

> Configurar identidade e emitente sem código da marca fixo: Nome, logo, endereço e dados bancários vêm de configuração e são congelados na Invoice final. Reuso entre Renaissance e Prime Beauty por instâncias separadas com configuração e banco isolados (D10).

## Objetivo

Permitir que a mesma base de código do CRM rode em instâncias separadas para diferentes marcas (starting com **Prime Beauty**, mantendo **Renaissance Bio** como padrão retrocompatível), sem texto de marca fixo na interface, PDFs, mensagens de WhatsApp, gamificação ou prompts de IA.

## Fora do escopo

- Arquitetura multiempresa (multi-tenant) em banco compartilhado (descartada pela decisão D10: instâncias separadas).
- Alteração de namespaces C# (`Renaissance.Api.*`) ou nome da solução `.sln`.
- Provisionamento de infraestrutura na nuvem / cadastro de catálogo da Prime Beauty (serão tratados na CRM-047).
- Mudanças no congelamento de snapshot de propostas já implementado em `CompanySettings` / `ProposalService`.

## Regras e critérios de aceite

R1. WHEN a instância inicia com variáveis de configuração de marca (`Branding:*`) ou com `CompanySettings` cadastrada THE sistema SHALL resolver a identidade ativa usando prioridade: `CompanySettings.TradeName` → `CompanySettings.LegalName` → `Branding:BrandName` → `"Renaissance Bio"`. [fonte: `keel/backlog.md` CRM-046; `CompanySettingsService.cs`]

- AC-1.1 GIVEN uma instância sem `Branding:BrandName` e sem `CompanySettings` WHEN a identidade é consultada THEN retorna `"Renaissance Bio"` e tagline `"LATAM Wholesale CRM"`.
- AC-1.2 GIVEN uma instância com `Branding:BrandName = "Prime Beauty"` e sem `CompanySettings` WHEN a identidade é consultada THEN retorna `"Prime Beauty"`.
- AC-1.3 GIVEN uma instância com `CompanySettings` salva com `TradeName = "Prime Beauty Global"` WHEN a identidade é consultada THEN retorna `"Prime Beauty Global"` e a `LogoUrl` configurada (se houver).

R2. WHEN um cliente HTTP (mesmo não autenticado) chama `GET /api/branding` THE API SHALL retornar HTTP 200 contendo apenas os campos públicos de identidade (`brandName`, `shortName`, `tagline`, `emailPlaceholder`, `logoUrl`), sem expor CNPJ/Tax ID, endereço, dados bancários ou qualquer dado sensível. [fonte: `docs/PRD Corporativo - CRM Renaissance.md` §5; `keel/product.md` princípio 5]

- AC-2.1 GIVEN uma requisição anônima para `GET /api/branding` WHEN executada THEN retorna 200 com `brandName`, `shortName`, `tagline`, `emailPlaceholder` e `logoUrl`, e não contém `taxId`, `internationalBankDetails` nem `address`.
- AC-2.2 GIVEN uma requisição para `GET /api/health` WHEN executada com `Branding:BrandName = "Prime Beauty"` THEN retorna `application` refletindo a marca configurada (`"Prime Beauty CRM"`).

R3. WHEN o sistema gera PDFs de ficha técnica de catálogo, PDFs de relatórios comerciais, mensagens de WhatsApp (teste e resumo diário), níveis de gamificação ou prompts de IA THE sistema SHALL usar a marca e o contexto de negócio configurados em vez de `"Renaissance Bio"` fixo. [fonte: `keel/backlog.md` CRM-046]

- AC-3.1 GIVEN marca configurada como `"Prime Beauty"` WHEN o PDF de ficha técnica ou relatório diário/semanal é gerado THEN cabeçalho/rodapé contém `"Prime Beauty"` e não contém `"Renaissance Bio"`.
- AC-3.2 GIVEN marca configurada como `"Prime Beauty"` WHEN mensagem de teste ou digest diário do WhatsApp é montada THEN o texto exibe `"Prime Beauty"` em vez de `"Renaissance Bio"`.
- AC-3.3 GIVEN marca configurada como `"Prime Beauty"` e `Branding:AiBusinessContext` customizado WHEN um prompt de IA é enviado ao `IGeminiClient` THEN o system prompt referencia `"Prime Beauty"` e o contexto configurado, sem mencionar `"Renaissance Bio"`.
- AC-3.4 GIVEN marca configurada como `"Prime Beauty"` WHEN os níveis de gamificação são calculados THEN o nível 10 usa `Branding:LegendTitle` (ou `"{BrandName} Legend"`) em vez de `"Renaissance Legend"`.

R4. WHEN a interface web (`wwwroot/index.html`) é carregada ou quando `CompanySettings` é atualizada THE interface SHALL aplicar dinamicamente a identidade obtida de `GET /api/branding` no título da página (`document.title`), wordmarks (login, cabeçalho, rodapé), título do modal Ask AI, selo de IA e placeholders de e-mail/empresa. [fonte: `keel/backlog.md` CRM-046]

- AC-4.1 GIVEN `GET /api/branding` retornando `"Prime Beauty"` WHEN a página inicial carrega THEN o título da aba (`document.title`), wordmarks visíveis e modal Ask AI exibem `"Prime Beauty"`.

## Obrigações explícitas

- Casos de borda: valores em branco ou só espaços em `Branding:*` devem cair no fallback padrão sem lançar exceção; caracteres acentuados na marca devem ser sanitizados para ASCII nos PDFs (`ToAscii` / `ToAsciiSafe`).
- Invariantes: `GET /api/branding` nunca pode vazar dados privados da `CompanySettings` (Tax ID, dados bancários, endereço, telefone, e-mail interno).
- Comportamento existente que não muda: todos os testes atuais da Renaissance continuam passando sem necessidade de alterar variáveis de ambiente existentes; propostas emitidas continuam congelando o snapshot de `CompanySettings`.
- Erros e respostas: `GET /api/branding` sempre retorna HTTP 200 mesmo com banco vazio (sem `CompanySettings`).

## Perguntas e premissas

- Nenhuma pergunta em aberto. Decisão D10 confirmada pelo usuário em 2026-12-23: reuso por instâncias separadas (deploy e banco isolados). Caso `Branding:AiBusinessContext` não seja informado, o fallback configurável descreve exportação/distribuição B2B de cosméticos e estética, ajustável por variável de ambiente sem novo deploy de código.

## Conflitos entre fontes

- Nenhum.

## Alterações após confirmação

- Nenhuma.
