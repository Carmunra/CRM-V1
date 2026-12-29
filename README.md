# Renaissance CRM

CRM comercial para equipes de vendas internacionais. Reúne clientes, oportunidades e propostas em USD, da prospecção ao registro do resultado comercial.

**ASP.NET Core · .NET 10 · PostgreSQL 16 · Docker Compose**

[Funcionalidades](#funcionalidades) · [Execução local](#execução-local) · [Testes](#compilar-e-testar) · [Backup e restauração](#backup-e-restauração) · [Documentação](#documentação)

## Engineering walkthrough · Quote approval

A sales rep needs an exception to a minimum price. The manager should approve the exact terms the customer will receive. The API calculates totals and checks the revision so two edits cannot silently overwrite each other.

```mermaid
flowchart TD
 A[Draft quote] --> B{Below price floor?}
 B -->|Yes| C[Manager review]
 B -->|No| D[Eligible for issue]
 C -->|Approved| D
 C -->|Revise| A
 D -->|Edit draft| A
 D -->|Issue| E[Issued quote]
```

**Try this locally** · Create a draft with one item below its floor, approve it, then change the quantity while keeping the unit price below the floor. Verify that the old approval no longer authorizes issuance. For a concurrency check, open the same revision twice and save both edits in sequence. The second stale update should fail.

[API tests](src/Renaissance.Api.Tests/) · [Build and test](#compilar-e-testar) · [Local setup](#execução-local)

The in-memory test suite exercises application behavior. Use PostgreSQL separately to verify migrations and database-specific behavior.

## Funcionalidades

| Área | O que o MVP entrega |
| --- | --- |
| Clientes | Carteira compartilhada pela equipe comercial, busca, cadastro como lead, conversão manual para cliente e auditoria de alterações. |
| Funil comercial | Kanban com oportunidades vinculadas a clientes, filtros, mudança de etapa, histórico de contatos, pausa com follow-up, retomada e encerramento com motivo. |
| Catálogo | Produtos com preço de referência e preço mínimo em USD. Gerentes comerciais e o master global podem atualizar o catálogo. |
| Propostas | Itens livres ou do catálogo, desconto, frete, validade e condições comerciais. Valores são calculados na API. Alterações concorrentes são tratadas por controle de revisão. |
| Aprovação e emissão | Itens abaixo do piso exigem aprovação gerencial. Alterar o rascunho invalida a aprovação anterior. Cada emissão congela os dados em uma versão e gera um PDF em português, inglês ou espanhol. |
| Acompanhamento | Registro manual de envio, por data e canal, e do resultado comercial. Os eventos aparecem no histórico da oportunidade. |

O MVP cobre a cotação comercial. Invoice final, pagamentos, estoque, expedição e os demais módulos corporativos constam no [escopo do projeto](docs/MVP%20Comercial%20-%20Escopo%20e%20Fluxo.md).

## Execução local

Use **.NET SDK 10 atualizado**, **Docker Desktop** ou Docker Engine com Compose v2, e **PowerShell 7**. Execute os comandos na raiz do repositório.

### 1. Configurar e migrar o banco

```powershell
$env:CRM_POSTGRES_DB = "renaissance_crm"
$env:CRM_POSTGRES_USER = "crm_dev"
$env:CRM_POSTGRES_PASSWORD = Read-Host "Senha local do PostgreSQL" -MaskInput
$connection = [System.Data.Common.DbConnectionStringBuilder]::new()
$connection["Host"] = "127.0.0.1"
$connection["Port"] = 5433
$connection["Database"] = $env:CRM_POSTGRES_DB
$connection["Username"] = $env:CRM_POSTGRES_USER
$connection["Password"] = $env:CRM_POSTGRES_PASSWORD
$env:ConnectionStrings__DefaultConnection = $connection.ConnectionString

docker compose up -d --wait database
dotnet tool restore
dotnet ef database update --project src/Renaissance.Api/Renaissance.Api.csproj
```

O Compose publica o PostgreSQL na porta `5433`. Ao reutilizar o volume, mantenha a senha que o inicializou. Para interromper a API e o banco, pressione `Ctrl+C` no terminal da API e execute `docker compose down`, que preserva o volume.

### 2. Criar a primeira conta e iniciar

```powershell
$env:CRM_JWT_SIGNING_KEY = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
dotnet run --project src/Renaissance.Api/Renaissance.Api.csproj -- --bootstrap-admin
dotnet run --project src/Renaissance.Api/Renaissance.Api.csproj --launch-profile http
```

Execute `--bootstrap-admin` uma vez, com o banco ainda sem usuários. Ele solicita nome, e-mail e uma senha de pelo menos 12 caracteres para a primeira conta, que recebe acesso de master global. Nas próximas execuções, inicie a API com a mesma chave de sessão. Mantenha credenciais fora do Git e, em produção, configure HTTPS, um gerenciador de segredos e `AllowedHosts` com o domínio real da aplicação (o padrão local aceita apenas `localhost;127.0.0.1;[::1]`). O servidor aceita `X-Forwarded-Proto`/`X-Forwarded-For` de proxy reverso, persiste chaves de Data Protection (CSRF) em `core.chaves_protecao_dados`, aplica cabeçalhos HTTP defensivos, limita tentativas de login (rate limiting + bloqueio após 5 senhas inválidas) e revoga sessões no servidor ao fazer logout ou alterar credenciais/privilégios.

Abra [localhost:5150](http://localhost:5150) e faça login. Use a aba **Empresa Emitente** para cadastrar os dados do emitente antes de gerar propostas.

### Acesso por perfil

| Perfil | Acesso principal |
| --- | --- |
| Comercial | Clientes, oportunidades, catálogo para consulta e edição dos próprios rascunhos. |
| Gerente Comercial | Acesso comercial, edição de rascunhos de outros vendedores, gestão do catálogo e decisão sobre preços abaixo do mínimo. |
| Administrativo | Gestão de contas e configuração do emitente. |
| Master global | Acesso às áreas administrativa e comercial. |

A API aplica as permissões no servidor. A sessão usa JWT em cookie HttpOnly com duração de oito horas. Operações de escrita autenticadas e o login exigem token CSRF.

## Compilar e testar

```powershell
dotnet restore Renaissance.Crm.sln -m:1
dotnet build Renaissance.Crm.sln --no-restore -m:1
dotnet test Renaissance.Crm.sln --no-restore --no-build -m:1
```

Os testes de [Renaissance.Api.Tests](src/Renaissance.Api.Tests/) cobrem autenticação, autorização, clientes, oportunidades, catálogo e o ciclo da proposta. O cenário de ponta a ponta usa TestServer e EF Core InMemory. A seção de execução local aplica as migrações em PostgreSQL.

<details>
<summary>Rotas da API</summary>

| Área | Rotas |
| --- | --- |
| Saúde e disponibilidade | `GET /api/health`, `GET /api/ready` |
| Sessão e contas | `/api/auth/*`, `/api/admin/users` |
| Clientes | `/api/clients`, `/api/clients/{id}` |
| Funil | `/api/opportunities`, `/api/opportunities/search`, `/api/opportunities/{id}` e ações de etapa, pausa, retomada, encerramento, contatos e histórico |
| Catálogo e emitente | `/api/catalog/products`, `/api/company-settings` |
| Propostas | `/api/opportunities/{opportunityId}/proposals`, `/api/proposals/{id}` com subrotas `/approval` e `/versions` |
| Versões | `/api/proposal-versions/{versionId}` com subrotas `/pdf`, `/send` e `/outcome` |

</details>

## Backup e restauração

Faça o dump no contêiner e copie o arquivo binário para o computador. Use no exemplo uma pasta fora do repositório.

```powershell
$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$dump = "renaissance-crm-$timestamp.dump"
docker compose exec -T database pg_dump -U $env:CRM_POSTGRES_USER -d $env:CRM_POSTGRES_DB -Fc -f "/tmp/$dump"
docker compose cp "database:/tmp/$dump" (Join-Path $env:USERPROFILE $dump)
```

Para testar a restauração, copie um dump para o contêiner e carregue-o em um banco vazio separado.

```powershell
$restoreDb = "renaissance_restore_$timestamp"
docker compose cp (Join-Path $env:USERPROFILE $dump) "database:/tmp/restore.dump"
docker compose exec -T database createdb -U $env:CRM_POSTGRES_USER $restoreDb
docker compose exec -T database pg_restore -U $env:CRM_POSTGRES_USER -d $restoreDb --exit-on-error /tmp/restore.dump
```

## Documentação

| Referência | Conteúdo |
| --- | --- |
| [Visão do produto](docs/Documento%20de%20Vis%C3%A3o%20-%20CRM%20Renaissance.md) | Objetivos, usuários e fluxo corporativo. |
| [Escopo do MVP](docs/MVP%20Comercial%20-%20Escopo%20e%20Fluxo.md) | Fluxo mínimo da operação comercial. |
| [PRD](docs/PRD%20Corporativo%20-%20CRM%20Renaissance.md) | Requisitos e permissões. |
| [DER](docs/DER%20-%20Arquitetura%20e%20Modelagem%20de%20Dados%20-%20CRM%20Renaissance.md) | Entidades, relacionamentos e integridade. |
| [Arquitetura de telas](docs/Arquitetura%20de%20Telas%20-%20UX-UI%20-%20CRM%20Renaissance.md) | Navegação e desenho das telas. |
| [Roteiro do MVP](docs/Roteiro%20de%20trabalho%20-%20MVP%20Comercial.md) | Sequência de implementação e verificações. |
| [Fluxo Keel](keel/README.md) | Requisitos, tarefas e aprovações. Esta cópia do repositório precisa do script local `keel/bin/flow.mjs` para executar os comandos e o teste do Keel. |

A aplicação e a interface estática estão em [src/Renaissance.Api](src/Renaissance.Api/). A persistência usa EF Core com PostgreSQL e migrações versionadas. A separação em serviços por domínio é uma [direção de arquitetura](keel/product.md#direção-técnica-proposta).
