# CRM Renaissance — desenvolvimento local

Primeiro recorte técnico da tarefa **CRM-003** do CSV: iniciar a API .NET, a tela inicial e o PostgreSQL local.

## Requisitos

- .NET SDK 10
- Docker Desktop com Docker Compose

## Iniciar

No terminal, na raiz do projeto:

1. Inicie o banco:

   ```powershell
   docker compose up -d database
   ```

2. Em outro terminal, inicie a aplicação:

   ```powershell
   dotnet run --project src/Renaissance.Api
   ```

3. Abra `http://localhost:5150`. A tela consulta `http://localhost:5150/api/health` para mostrar se a API está ativa.

As credenciais no `docker-compose.yml` são somente para uso local. Não as reutilize em ambiente publicado.

## Parar

- Interrompa a API com `Ctrl+C`.
- Pare o banco com `docker compose down`.
