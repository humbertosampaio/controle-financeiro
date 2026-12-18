# Adaptador da Pluggy

- **Só aqui se conhece a Pluggy.** O projeto implementa a `IFonteOpenFinance` com o `Pluggy.SDK`, e nenhum tipo do SDK sai dele: a porta devolve os value objects do domínio (o `DependenciasCamadasTests` confere).
- **Uma instância do `PluggyClient` por sincronização.** O `PluggyAPI` autentica na primeira chamada e guarda a apiKey, que vale 2 horas e que ele não renova: nada daqui é singleton. O `PluggyClient` é um client tipado, com uma operação por endpoint usado, e o `PluggyAPI` não sai dele.
- **O significado dos campos fica nas extensões** de `Extensions/`: a data em Brasília, o sinal do cartão, a fatura fechada, o final. Quem monta a conexão, o extrato e as faturas lê esses membros, e não os campos crus. Cada classe de leitura documenta no `<remarks>` o que se viu nos dados reais e de que a leitura depende, como os leitores de arquivo (`Infrastructure.Importacao/CLAUDE.md`).
- **Falha sem dado.** A `FalhaOpenFinance` tem mensagem fixa, sem o corpo da resposta nem o número de conta. Do `number`, só o final sai do projeto.
- **A seção `Pluggy` é obrigatória** no host que chama o `AddInfrastructurePluggy`, e é conferida na partida.
