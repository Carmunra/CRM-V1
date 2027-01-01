# Implantação — Instância Separada (Prime Beauty)

Este guia descreve como provisionar e operar uma **instância separada** do CRM (mesmo repositório `Carmunra/CRM-V1`, banco de dados e segredos 100% isolados), usando **Prime Beauty** como referência (decisão D10 / CRM-046 / CRM-047).

## Arquitetura isolada (Railway)

Cada marca/empresa roda em seu próprio projeto no Railway, com:
- **PostgreSQL dedicado** (`Postgres`) — sem compartilhamento de tabelas ou credenciais com a instância `renaissance-crm`.
- **Serviço da API + UI** (`prime-beauty-crm-api`) conectado à branch `main` de `Carmunra/CRM-V1` usando o [Dockerfile](../Dockerfile) da raiz.
- **Domínio público próprio** (`*.up.railway.app` ou domínio customizado).

## Variáveis de ambiente obrigatórias

Nunca versione valores reais de segredos ou senhas no Git. Configure-as diretamente na aba **Variables** do serviço no Railway:

| Variável | Exemplo / Valor | Observação |
| --- | --- | --- |
| `DATABASE_URL` | `${{Postgres.DATABASE_URL}}` | Referência ao PostgreSQL do mesmo projeto |
| `Database__AutoMigrate` | `true` | Aplica migrações EF Core automaticamente no boot |
| `PORT` | `8080` | Porta exposta pelo `Dockerfile` |
| `AllowedHosts` | `<dominio-publico-railway>` | Apenas o domínio real da instância (sem `*`) |
| `Auth__JwtSigningKey` | `<chave aleatória >= 32 bytes>` | Exclusiva desta instância |
| `BootstrapAdmin__Name` | `Jonathan Dantas` | Nome do primeiro Master Global (usado só se o banco estiver sem usuários) |
| `BootstrapAdmin__Email` | `jonathan.oliveira.da@gmail.com` | E-mail do primeiro Master Global |
| `BootstrapAdmin__Password` | `<senha forte >= 12 caracteres>` | Pode ser removida após o primeiro boot ou trocada na UI |
| `Branding__BrandName` | `Prime Beauty` | Nome exibido na UI, PDFs, `/api/health`, WhatsApp e IA |
| `Branding__ShortName` | `PRIME BEAUTY` | Selo curto (ex.: card de IA) |
| `Branding__Tagline` | `Wholesale CRM` | Subtítulo exibido no login, sidebar e rodapé |
| `Branding__AiBusinessContext` | `B2B wholesale cosmetics and aesthetics export` | Contexto de negócio injetado nos prompts de IA |
| `Branding__EmailPlaceholder` | `contato@primebeauty.com` | Placeholder no cadastro de usuários |

### Variáveis opcionais (integrações)

| Variável | Uso |
| --- | --- |
| `Gemini__ApiKey` | Habilita sugestões de plano semanal, fechamento diário e Ask AI |
| `WhatsApp__BaseUrl`, `WhatsApp__ApiKey`, `WhatsApp__InstanceName` | Integração com Evolution API (ex.: `primebeauty-crm`) |

## Checklist pós-deploy (primeiro uso)

1. Confirmar `GET https://<dominio>/api/health` retornando `{"status":"ok","application":"Prime Beauty CRM"}`.
2. Confirmar `GET https://<dominio>/api/branding` retornando `brandName: "Prime Beauty"` sem campos sensíveis.
3. Acessar `https://<dominio>`, autenticar com a conta Master inicial e:
   - Preencher **Empresa Emitente** (razão social, nome fantasia, CNPJ/Tax ID, endereço, dados bancários e logo);
   - Cadastrar os produtos iniciais no **Catálogo**;
   - Cadastrar os **Scripts de Venda** da equipe;
   - Criar as contas dos vendedores (se houver outros usuários) e iniciar o cadastro de leads/prospecção.

## Alternativa gratuita permanente: Render + Neon

Para rodar sem limite de trial de 30 dias, use o Blueprint [render.yaml](../render.yaml) combinado com **Neon PostgreSQL**:

1. **Banco no Neon (`https://neon.tech`):**
   - Faça login com GitHub, crie um projeto gratuito (ex.: `prime-beauty-crm`) e copie a **Connection string** (`postgresql://...?sslmode=require`).
2. **Aplicação no Render (`https://render.com`):**
   - Faça login com GitHub → clique em **New → Blueprint** → selecione o repositório `Carmunra/CRM-V1`.
   - O Render lerá `render.yaml` automaticamente (com o `Dockerfile`, health check `/api/health`, `Auth__JwtSigningKey` gerado automaticamente e toda a paleta visual/logo da Prime Beauty).
   - Preencha apenas os 2 campos solicitados:
     - `DATABASE_URL`: cole a connection string do Neon.
     - `BootstrapAdmin__Password`: defina uma senha forte com pelo menos 12 caracteres para a conta Master inicial.
   - Clique em **Apply** e aguarde o deploy ficar **Live**.
3. **Pós-deploy:**
   - Opcionalmente, restrinja `AllowedHosts` nas variáveis do Render para o hostname exato gerado (ex.: `prime-beauty-crm.onrender.com`).
   - Acesse `https://<seu-app>.onrender.com`, valide `/api/health`, `/api/ready` e `/api/branding` e importe/cadastre o catálogo.

