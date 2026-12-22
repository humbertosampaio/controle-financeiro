# Convenções de C#

Valem para todo o código de `src/` e, salvo onde está escrito "só em `src/`", também para o de `tests/`. Código novo segue as regras, e o existente só muda quando for tocado.

O build confere com gate as regras CF, o IDE0021 e, só em `src/`, o IDE0005 (using sem uso) e o CA1851 (enumeração múltipla no mesmo método); o texto de cada uma fica no [catálogo dos analisadores](ControleFinanceiro.Analyzers/README.md). O resto o `revisor-convencoes` cobra.

## Nomes

- **Sem preposição (preferência, sem gate).** Identificador de tipo, membro, parâmetro ou variável junta os substantivos direto, sem "do", "da", "de", "dos" ou "das": `PagamentoFaturaAnterior`, `importacoesFaturaMes`. O nome de teste, uma frase, fica de fora. "Em", "Por" e "Para" ficam quando dizem o papel do argumento: `ListarFaturaEmAsync(mes)`, `ListarPagasPorAsync(ids)`, `ReprojetarPara(data)`.
- **O nome diz o que guarda.** Quando o nome de uma variável ou parâmetro qualifica um objeto, o tipo vai no nome: `cartaoOutroUsuario`, e não `outroUsuario`, que parece um `Usuario`. Tipo, membro e variável levam o conceito inteiro, com o termo do domínio, e se entendem sem o `<summary>`: `CandidatoPagamentoFaturaUnico`, e não `CandidatoUnico`. O `bool` se lê como pergunta: `TransacaoAguardaVinculo`, e não `TransacaoLivre`. O "só" vira "Apenas" (`ApenasDocumento`), porque `So` se confunde com o inglês.
- **Método começa por verbo**, também no domínio: `ObterVencimentoNoMes`, e não `VencimentoDa`.
- **Plural sozinho é coleção.** O membro que conta leva `Quantidade`: `Parcela.QuantidadeParcelasAnteriores`, e não `Anteriores`. Fica de fora o `int`, que já diz que conta (`MesReferencia.Anterior(int meses)`).
- **O sufixo diz a camada.** Serviço de domínio termina em `Service` (`PagamentoFaturaService`) e o que ele devolve não leva sufixo (`CandidatoPagamentoFatura`). Serviço da Application termina em `AppService` (`ImportacaoExtratoAppService`), e o que ele devolve, em `Dto` (`ExtratoImportadoDto`); o campo e o parâmetro que o recebem por DI levam o mesmo sufixo (`_importacaoExtratoAppService`). A WebApi usa `Request` e `Response`, e a fronteira com o modelo, `ParaModeloService` e `ParaModelo`. O `NomesCamadaTests` confere os sufixos dos serviços, e o CF0009b, o `Result`.

## Forma do código

- **Cadeia fluent que deixaria a linha longa quebra uma chamada por linha**, cada uma começando pelo `.` e um nível abaixo da origem (`pendentes` / `.Select(...)` / `.ToArray()`). Cadeia curta fica numa linha.
- **Número ou texto mágico ganha nome que diga o que representa**: argumento nomeado (`Pagar(pago: true)`), variável ou constante (`FaturaDeTeste.QuantidadeCartoes`). O CF0011 cobra só o argumento literal entre irmãos, e o `AddDays(1)` fica como está.
- **Parâmetro genérico, retorno específico**, sem abstração vazada. Quem serve às duas origens recebe a `Transacao`; quem só serve à conta, a `TransacaoConta`. Na coleção, o parâmetro público é o mais genérico que o algoritmo aceita (`IEnumerable<T>` só com LINQ, `IReadOnlyCollection<T>` com `Count`, `IReadOnlyList<T>` com índice), e ele devolve `IReadOnlyList<T>` ou `IReadOnlyCollection<T>`. O privado recebe o tipo de quem chama e devolve o mais específico que monta: `T[]` se quem chama não a altera, `List<T>` se um método dela (`Add`, `Find`) lhe serve.
- **Tipo `internal` que um teste usa vira `public`**: o repositório não usa `InternalsVisibleTo`.
- **Dentro da própria classe, o campo privado** (`_cartoes.Exists(...)`), e não a propriedade exposta.
- **Comentário que repete o código, que o diff desatualizou ou que anuncia um uso futuro** sai.
- Só em `src/`: **chamada que não depende do elemento da lambda ou do laço é feita antes dela**, para não se repetir a cada iteração (o `IdBeneficiario.From(guid)` antes do `FirstOrDefault`). Vale para método e conversão; ler na lambda uma propriedade ou um índice já calculados fica.
- Só em `src/`: **sequência lazy lida mais de uma vez é materializada antes** com `.ToArray()`. O CA1851 pega a releitura no mesmo método; conte também as leituras nos métodos que a recebem.

## Value objects, nulos e conversões

- **Cast ou `Criar`.** O valor sabidamente válido (teste, generator, conversão EF, o que o código calculou) vem pelo `explicit operator` do primitivo ou, no value object de mais de um campo, por `Criar(...).Value` ([padrões de domínio, §7](../docs/padroes-de-dominio.md#7-value-objects-e-ids)); com entrada do usuário ou de uma fonte externa, use o `Criar` e trate o `Result`.
- **Value object se compara, ordena e agrupa inteiro** (`OrderBy(p => p.Key)`, `c.Sufixo == sufixo`), sem abrir o `.Value`: quem decide a comparação é o `GetEqualityComponents`. Para comparar com um primitivo, converta o primitivo para o value object (`b.Id == IdBeneficiario.From(guid)`), e não o contrário. A entidade também, pelo `Equals` do `Entity<TId>`; o `.Id` só quando do outro lado há só o id.
- **O `Maybe<T>` tem conversão implícita de `T?`**: devolva o valor direto, sem `Maybe.From`.

## Texto e SmartEnum

- **Texto num lugar só.** Texto que se repete no `src` (mensagem, chave, nome de parâmetro) vira constante usada em todos os pontos, para um rename não deixar um deles para trás. A mensagem fixa do domínio chega às outras camadas pelo `Result` ou pelo `Erro` que a carrega, e nenhuma a redefine: o `Fatura.ConferirPagamentoAnterior` falha com o próprio texto, e a API lê o `.Error`. Nos testes, o assert copia o literal, para não conferir o resultado com o código que o produziu.
- **Nome de código vem do código**, para o rename levá-lo junto: `nameof` na string interpolada e no assert (`$"O evento {tipo.Name} não declara o {nameof(DomainEventNameAttribute)}."`), e `<see cref>`, e não `<c>`, no comentário XML. Fica o literal quando o `nameof` piora a leitura e o teste já falha no rename (o `"Classe.Propriedade"` do FluentValidation). O nome gravado como dado, como o do `DomainEventName`, é contrato, e não nome de código: o assert o copia literal.
- **Código e nome de SmartEnum vêm do SmartEnum**, e nunca do literal, num texto ou num valor. Use o próprio SmartEnum sempre que der: ele dá o código pelo operador implícito e o nome pelo `ToString()`; a propriedade fica para onde ele não dá o que se quer (o CF0013 aponta o `.Value` dispensável). Ficam de fora o atributo, que exige constante, e o assert de teste.

## Configuração

**Valor que só vale na máquina de desenvolvimento** (endereço local, porta, caminho do repositório) vai no `appsettings.Development.json` do entrypoint, e o endereço vai completo, sem rota montada no código. O host que roda fora de Development (o MCP e o agente) carrega esse arquivo sempre. Secret fica na configuração do host, nunca em arquivo versionado: User Secrets em dev, variável de ambiente ou cofre no servidor.

**Options é `sealed record` com `init`**, conferido na partida (`AddValidatedOptions`), e o teste o varia com `with`. O `required` só diz ao compilador que a propriedade não fica nula; quem exige o valor é o validator, e o `Must` dele leva `WithMessage`.

## Injeção de dependência

**Transiente, depois scoped, depois singleton.** Serviço sem estado é transiente, mesmo que dependa de algo scoped. Scoped só quando a instância guarda estado de uma requisição ou chamada (o `DbContext`); singleton só para instância compartilhada sem estado mutável (o `TimeProvider.System`). O tempo de vida decide quanto dura a instância, e não o valor que ela devolve: o `IUsuarioAtual` que lê a configuração ou a rota a cada acesso é transiente.

## Orquestração com `Result` (diretriz, não regra)

Prefira uma cadeia plana de métodos ao encadear etapas que devolvem `Result` ou `Maybe`, mas a legibilidade decide: quando a forma plana ficar mais difícil de ler que um `Bind` aninhado curto, um `if (result.IsFailure) return ...` ou um laço comum, use a alternativa. A forma preferida:

- as etapas se encadeiam com `Bind`, `Map`, `Ensure`, `MapError` e `Match` no mesmo nível, sem `Bind` dentro do lambda de outro e sem query syntax;
- cada etapa é um método privado que recebe só o que a anterior produziu, como method group quando a assinatura bate (`.Bind(Resolver)`);
- quando a etapa seguinte precisa de mais de um valor, a anterior devolve uma tupla nomeada com alias no topo do arquivo, com namespace completo (`using Resolvido = (System.Collections.Generic.IReadOnlyList<...> Novas, ...);`), em vez de closure. Campos que formam um conceito com nome (o que a etapa cria, grava ou resume), ou sobre os quais decide uma regra do domínio, viram tipo na camada da regra (`LoteImportacaoCartao`);
- o método que monta a tupla pode aninhar um nível, um `Bind` com o `Map` que junta os dois valores (`ConexaoPluggy.CriarConta`);
- resultados já calculados e independentes entre si se juntam com `Result.Combine`, e não com um `if` por resultado; o tipo de erro próprio implementa `ICombine` para entrar nele;
- laço sobre I/O pode ser imperativo, dentro de um método que devolve `Result`;
- o `Result` consumido nas duas pontas termina num `Match`, e não em `TryGetValue` com `if` nem em `Tap` e `TapError`.

Exemplo: `CadastrarLoteCategoriasEndpoint.HandleAsync`.
