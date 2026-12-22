# Adaptador da Pluggy

- **Só aqui se conhece a Pluggy.** O projeto implementa a `IFonteOpenFinance` com o `Pluggy.SDK`, e nenhum tipo do SDK sai dele: a porta devolve os value objects do domínio (o `DependenciasCamadasTests` confere).
- **Uma instância do `PluggyClient` por sincronização.** O `PluggyAPI` autentica na primeira chamada e guarda a apiKey, que vale 2 horas e que ele não renova: nada daqui é singleton. O `PluggyClient` é um client tipado, com uma operação por endpoint usado, e o `PluggyAPI` não sai dele.
- **O significado dos campos fica nas extensões** de `Extensions/`: a data em Brasília, o sinal do cartão, a fatura fechada, o final. Quem monta a conexão, o extrato e as faturas lê esses membros, e não os campos crus. Cada classe de leitura documenta no `<remarks>` o que se viu nos dados reais e de que a leitura depende: o sinal, o que cada tipo ou categoria significa, como se reconhece o pagamento da fatura. Ganha teste a expectativa que decide o que a leitura faz e que uma mudança no código poderia quebrar; o cenário raro e pouco sujeito a regressão pode ficar só documentado. Valor, descrição e nome real nunca entram.
- **A importação é idempotente.** Sincronizar de novo o mesmo período não duplica transação. A chave de deduplicação é estável e documentada: sai da identidade composta do lançamento, com a posição entre lançamentos idênticos.
- Para conhecer uma resposta, leia em `dados/` só os campos e os formatos, e descreva a estrutura, nunca valores.
- **Falha sem dado.** A `FalhaOpenFinance` tem mensagem fixa, sem o corpo da resposta nem o número de conta. Do `number`, só o final sai do projeto.
- **Chamada nova ou repetida à Pluggy:** antes, consulte o [consumo e as cotas](../../docs/pluggy.md) e atualize a lista de chamadas de lá.
- **A seção `Pluggy` é obrigatória** no host que chama o `AddInfrastructurePluggy`, e é conferida na partida.
