# Ambiente local

O que preparar uma vez por máquina antes de subir o AppHost (`dotnet run --project src/ControleFinanceiro.AppHost`), que sobe o Postgres, o Seq, a API e o worker.

1. **Aspire CLI** na mesma versão do `Aspire.Hosting.AppHost` do `Directory.Packages.props`. Ela dá o `aspire describe` e o `aspire logs`, que leem o estado e os logs dos recursos sem o navegador.

   ```bash
   dotnet tool install -g Aspire.Cli --version <versão>
   ```

   Ao atualizar o Aspire, atualize a CLI junto: `dotnet tool update -g Aspire.Cli --version <versão>`.

2. **Senha do Postgres** nos User Secrets do AppHost, nunca em `appsettings*.json` (inviolável 2 do `CLAUDE.md` da raiz):

   ```bash
   dotnet user-secrets set "Parameters:PostgresPassword" "<senha>" --project src/ControleFinanceiro.AppHost
   ```

3. **Senha de admin do Seq** nos User Secrets do AppHost. Escolha uma senha nova: ela vira a do usuário `admin` na primeira subida e depois fica no volume `seq-volume` (a configuração do Seq está em [docs/servidor-mcp.md](servidor-mcp.md#seq)):

   ```bash
   dotnet user-secrets set "Parameters:SeqAdminPassword" "<senha>" --project src/ControleFinanceiro.AppHost
   ```

O servidor MCP e o agente de conciliação não sobem pelo AppHost: os pré-requisitos deles estão no [docs/servidor-mcp.md](servidor-mcp.md) e no [docs/agente-conciliacao.md](agente-conciliacao.md).
