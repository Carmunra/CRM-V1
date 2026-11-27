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

Guarde a chave no gerenciador de segredos do ambiente e use a mesma chave ao iniciar a API. Não a grave no repositório. Para produção, use HTTPS e injete o segredo por secret store/variável de ambiente.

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

## Compilar e testar

```powershell
dotnet build Renaissance.Crm.sln --no-restore -m:1
dotnet test Renaissance.Crm.sln --no-restore -m:1
```

A suíte cobre login, autorização, persistência do modelo de clientes, validação HTTP do cadastro, edição compartilhada, conversão de status, trilha de auditoria e presença do formulário/diretório na página. Use os resultados da execução real; teste que não termina ou não conecta ao `testhost` não conta como aprovado. A verificação da migration exige PostgreSQL disponível.

## Encerrar

Interrompa a API com `Ctrl+C` e preserve o banco com:

```powershell
docker compose down
```
