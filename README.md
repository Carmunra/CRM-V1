# Renaissance CRM - desenvolvimento local

Base do MVP comercial em ASP.NET Core .NET 10, PostgreSQL 16 e interface estática. Inclui autenticação por JWT em cookie HttpOnly, gestão administrativa de usuários e autorização no servidor por departamento/perfil.

## Pré-requisitos

- .NET SDK 10
- Docker Desktop com Docker Compose

## Preparar o banco

Na raiz do repositório, em PowerShell, configure credenciais locais. Use a mesma senha enquanto reutilizar o volume do banco; os valores ficam apenas no processo local e não são gravados no repositório.

```powershell
$env:CRM_POSTGRES_DB = "renaissance_crm"
$env:CRM_POSTGRES_USER = "crm_dev"
$securePassword = Read-Host "Senha local do PostgreSQL" -AsSecureString
$env:CRM_POSTGRES_PASSWORD = [Net.NetworkCredential]::new("", $securePassword).Password
$env:ConnectionStrings__DefaultConnection = "Host=127.0.0.1;Port=5433;Database=$($env:CRM_POSTGRES_DB);Username=$($env:CRM_POSTGRES_USER);Password=$($env:CRM_POSTGRES_PASSWORD)"

docker compose up -d database
dotnet tool restore
dotnet ef database update --project src\Renaissance.Api\Renaissance.Api.csproj --startup-project src\Renaissance.Api\Renaissance.Api.csproj
```

O PostgreSQL publica a porta `5433` e guarda os dados no volume `renaissance_crm_data`. `docker compose down` preserva o volume; não use `-v` se quiser manter os dados. Ao abrir outro PowerShell, informe a mesma senha configurada na primeira inicialização do volume.

## Criar o primeiro administrador

Gere uma chave local de sessão e crie a conta inicial. O comando só funciona quando ainda não há usuários; ele solicita a senha sem exibi-la.

```powershell
$env:CRM_JWT_SIGNING_KEY = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
dotnet run --project src\Renaissance.Api\Renaissance.Api.csproj -- --bootstrap-admin
```

Guarde a chave no gerenciador de segredos do ambiente e use a mesma chave ao iniciar a API. Não a grave no repositório. Para produção, use HTTPS, injete o segredo por secret store/variável de ambiente e configure `AllowedHosts` com o domínio real da aplicação (o padrão local aceita apenas `localhost;127.0.0.1;[::1]`). O servidor já aceita `X-Forwarded-Proto`/`X-Forwarded-For` de proxy reverso, persiste chaves de Data Protection (CSRF) em `core.chaves_protecao_dados`, limita tentativas de login (rate limiting + bloqueio após 5 senhas inválidas), aplica cabeçalhos de segurança HTTP e revoga sessões no servidor ao fazer logout ou alterar credenciais/privilégios.

## Iniciar e acessar

```powershell
dotnet run --project src\Renaissance.Api\Renaissance.Api.csproj
```

O perfil local atende em `http://localhost:5150`. A página `/` apresenta o login. O cookie JWT dura 8 horas; operações autenticadas com alteração exigem token CSRF. `/api/health` e `/api/ready` permanecem públicos.

Departamentos habilitados nesta versão: `VENDAS` e `ADM`. Usuários VENDAS compartilham a carteira comercial; o perfil Gerente Comercial tem permissão adicional para editar propostas de outro vendedor. ADM administra contas pelos endpoints `/api/admin/users`. Endpoints administrativos validam autorização na API, mesmo em chamadas HTTP diretas.

## Cadastro de clientes

Depois de entrar com um usuário ativo do departamento `VENDAS`, a página inicial mostra o diretório compartilhado e o formulário de cliente. O novo cadastro começa como `Lead`; a conversão para `Customer` é manual e não pode ser desfeita. Campos fiscais e endereços são opcionais. Tipo, status e seguidores também são validados no servidor; cada criação e edição grava um evento append-only em `core.logs_auditoria` junto com a alteração.

Rotas autenticadas pela policy `sales`:

- `GET /api/clients` lista clientes; `?q=termo` filtra empresa, contato ou e-mail.
- `GET /api/clients/{id}` consulta um cadastro.
- `POST /api/clients` cria um cadastro e seu evento de auditoria na mesma operação.
- `PUT /api/clients/{id}` atualiza os dados e registra os estados anterior e novo.

Os tipos aceitos pela API são `Clinic`, `Pharmacy`, `Wholesaler`, `Distributor` e `Reseller`. Status: `Lead` e `Customer`. URLs de site e Instagram são normalizadas para HTTPS quando enviados sem protocolo; o Instagram também aceita identificador iniciado por `@`.

## Oportunidades, catálogo e propostas comerciais

Além do diretório de clientes, a versão do MVP Comercial entrega:

- **Empresa emitente (`core.configuracoes_empresa`):**
  - `GET /api/company-settings` consulta os dados do emitente (usuário autenticado).
  - `PUT /api/company-settings` cadastra/atualiza razão social, nome fantasia, CNPJ/Tax ID, endereço, contatos, dados bancários internacionais e URL de logo (policy `administrator`: `ADM`/`ADMINISTRATIVO` e master global; grava auditoria).
- **Catálogo comercial (`comercial.catalogo_produtos`):**
  - `GET /api/catalog/products` e `GET /api/catalog/products/{id}` (policy `sales`).
  - `POST /api/catalog/products` e `PUT /api/catalog/products/{id}` (policy `commercial-manager` + master global), validando preços positivos em USD com até 2 casas decimais e `minimumPrice <= referencePrice`.
- **Oportunidades e Kanban (`comercial.oportunidades`, `oportunidade_etapas`, `oportunidade_interacoes`):**
  - `GET /api/opportunities/search`, `GET /api/opportunities/{id}`, `POST /api/opportunities`, `POST /api/opportunities/{id}/stage`, `/pause`, `/resume`, `/close`, `/interactions` e `/timeline` (policy `sales`).
- **Propostas, aprovação, versões imutáveis, PDF e acompanhamento (`comercial.propostas`, `proposta_itens`, `proposta_versoes`, `proposta_eventos`):**
  - `GET/POST /api/opportunities/{opportunityId}/proposals` e `GET/PUT /api/proposals/{id}` com itens de catálogo ou livres em USD, desconto fixo, frete, validade, condições comerciais, idioma (`PT`, `EN`, `ES`), cálculo no servidor (`Total = Subtotal - Desconto + Frete`) e revisão otimista (`409`).
  - `POST /api/proposals/{id}/approval` (policy `commercial-manager`): aprova ou recusa rascunhos abaixo do preço mínimo com observação obrigatória e auditoria; editar o rascunho invalida a aprovação anterior.
  - `GET/POST /api/proposals/{id}/versions` e `GET /api/proposal-versions/{versionId}`: emite versões sequenciais imutáveis (`v1`, `v2`, ...) com snapshot completo do emitente, cliente, oportunidade e itens + idempotência.
  - `GET /api/proposal-versions/{versionId}/pdf` (policy `sales`): gera PDF 1.4 (`application/pdf`) em `PT`, `EN` ou `ES` exclusivamente a partir do snapshot congelado.
  - `POST /api/proposal-versions/{versionId}/send` e `/outcome`: registra envio manual (data + canal) e resultado comercial (`Pending`, `Accepted`, `Rejected`) na versão e na linha do tempo da oportunidade, sem mover o Kanban automaticamente nem acionar Financeiro/Logística.

## Compilar e testar

```powershell
dotnet build Renaissance.Crm.sln --no-restore -m:1
dotnet test Renaissance.Crm.sln --no-restore -m:1
node --test keel/tests/*.test.mjs
```

A suíte cobre login, autorização, persistência e API de clientes, oportunidades/Kanban, catálogo, rascunhos, aprovação gerencial, versões imutáveis, PDF em PT/EN/ES, envio manual, resultado comercial e o fluxo ponta a ponta do MVP (`MvpEndToEndTests`). Use os resultados da execução real; teste que não termina ou não conecta ao `testhost` não conta como aprovado. A verificação da migration em banco real exige PostgreSQL disponível.

## Backup e restauração (PostgreSQL Docker)

Com o serviço `database` em execução (`docker compose up -d database`), crie um backup lógico em arquivo comprimido:

```powershell
$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
docker compose exec -T database pg_dump -U $env:CRM_POSTGRES_USER -d $env:CRM_POSTGRES_DB -Fc > "backup-renaissance-$timestamp.dump"
```

Para restaurar em um banco vazio (preservando os schemas `core` e `comercial`):

```powershell
Get-Content -Raw -Encoding Byte "backup-renaissance-$timestamp.dump" | docker compose exec -T database pg_restore -U $env:CRM_POSTGRES_USER -d $env:CRM_POSTGRES_DB --clean --if-exists
```

Guarde os dumps fora do repositório (nunca faça commit de arquivos `.dump` ou `.sql` com dados reais).

## Limitações observadas no MVP Comercial

- **Escopo funcional:** proposta comercial é uma cotação; Invoice final, fila financeira, confirmação de pagamento, reserva de estoque, cubagem, Packing List, expedição, validação sanitária, RH e Jurídico ficam para etapas posteriores do backlog.
- **PDF nativo (.NET puro):** o gerador `ProposalPdfRenderer` produz PDF 1.4 corporativo sem dependências externas e não faz download remoto da `LogoUrl` no servidor (evitando SSRF e dependência de rede); a marca é exibida no cabeçalho com emblema tipográfico e dados de `core.configuracoes_empresa`.
- **Fuso horário na pausa:** `OpportunityService.PauseAsync` compara `followUpDate` com a data local do servidor (`DateTime.Now`), enquanto os demais registros utilizam UTC.
- **Validação em ambiente real:** os testes automatizados executam em `TestServer` com EF Core InMemory; aplicar as migrations no PostgreSQL 16 do Docker e percorrer a interface no navegador deve ser confirmado no ambiente com Docker ativo.

## Encerrar

Interrompa a API com `Ctrl+C` e preserve o banco com:

```powershell
docker compose down
```
