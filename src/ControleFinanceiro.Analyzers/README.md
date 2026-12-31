# Analisadores das convenções

Os analisadores deste projeto conferem no build as convenções de C# que o Roslyn não confere. O `Directory.Build.props` da raiz os liga em todo projeto da solução, menos neste e no dos testes deles, e o `TreatWarningsAsErrors` faz de cada diagnóstico um erro. O código gerado fica de fora: as Migrations (`generated_code = true` no `.editorconfig`) e o que o Vogen e o FastEndpoints geram. Nenhum analisador tem code fix: a mensagem do diagnóstico diz a correção, e quem lê o build, gente ou agente, a faz.

Este catálogo é a fonte do texto das regras que têm gate: o `src/CLAUDE.md` e o `revisor-convencoes` só apontam para cá. Os testes ficam em `tests/ControleFinanceiro.Analyzers.Tests`, com um caso que aponta, um que não aponta e um por exceção.

## CF0001

**Block body em método multilinha.** Método, operador, conversão ou função local cujo corpo passa de uma linha usa block body, inclusive uma instrução única quebrada em várias linhas. O `=>` serve quando a expressão ocupa uma linha só, na linha da assinatura ou logo abaixo.

- Fora: lambdas e propriedades. O construtor usa sempre block body, mesmo de uma linha, pelo IDE0021.
- Por quê: o `=>` esconde o começo e o fim do corpo quando a expressão quebra, e o IDE0022 do Roslyn só sabe exigir ou proibir o `=>`, sem olhar o número de linhas.

## CF0002

**Sem ternário com ramo de mais de uma linha.** Quando um ramo do `? :` quebra em várias linhas, use `if`. Ramos de uma linha cada podem ficar no ternário, mesmo com a expressão inteira em três linhas.

- Por quê: com um ramo quebrado, o `?` e o `:` se perdem no meio das linhas, e o leitor não vê onde um ramo acaba e o outro começa.

## CF0003

**Sem construtor primário em classe nem em struct.** A dependência vai para um campo `private readonly` (`_fixture`), atribuído num construtor comum; vale também para a classe de teste que recebe a fixture e para o value object que repassa o valor à base, como o `Reais`.

- Fora: records posicionais, cujo construtor primário declara as propriedades.
- Por quê: o parâmetro do construtor primário fica visível na classe inteira, sem `readonly` e sem o `_` que diz que é campo. O IDE0290 do Roslyn só sugere o construtor primário, e não aponta o que já existe.

## CF0004

**Extensões no bloco `extension` do C# 14**, e não com `this` no primeiro parâmetro. O helper privado que só as extensões usam fica no mesmo bloco.

- Vale também para o `ServiceDefaults/Extensions.cs`, que veio do template do Aspire: uma exceção a menos para lembrar.
- Por quê: o bloco junta as extensões do mesmo tipo e declara o receptor uma vez só, e o C# 14 permite nele propriedades de extensão, que o `this` não permite.

## CF0005

**`.ToArray()` ou `.ToList()` em vez de spread** para materializar uma sequência: `numeros.ToArray()`, e não `[.. numeros]`.

- Fora: a expressão de coleção que junta mais de um elemento, como `[.. a, .. b]` ou `[.. a, novo]`.
- Por quê: o spread sozinho só copia, e o `.ToArray()` diz o tipo da cópia no nome. O IDE0305, que pediria o spread, está desligado no `.editorconfig`.

## CF0006

**Duas conversões explícitas seguidas pedem uma forma melhor.** Um `(X)(string)y` costuma revelar o `explicit operator` direto de `Y` para `X` que falta, como o de `TextoObrigatorio` para `DocumentoMascarado`: crie-o.

- Só em `src/`: vem desligado e o `.editorconfig` o liga na seção `[src/**/*.cs]`. Nos testes, as duas conversões ficam quando o assunto é a passagem pelo tipo do meio, como num teste que monta um `TextoObrigatorio` de um literal.
- Por quê: a conversão pelo tipo do meio repete em cada lugar o caminho que o operador direto diria uma vez.

## CF0008

**Usings em ordem alfabética, com os `System.*` entre os demais**: a mesma ordem do formatador de imports do Roslyn com as duas opções do `.editorconfig` (`dotnet_sort_system_directives_first = false` e `dotnet_separate_import_directive_groups = false`). Cada unidade de compilação e cada namespace tem a sua lista, com os `extern alias` e os usings juntos, e o diagnóstico aponta a primeira diretiva fora de ordem.

- Como compara: primeiro o tipo da diretiva (`extern alias`, `global using`, `global using static`, `global using X =`, `using`, `using static`, `using X =`); depois os nomes, parte a parte, sem diferenciar maiúsculas e, no empate, com a caixa, por cultura e não ordinal (`Ab` < `AC`, `ab` < `Ab`, `A10` < `A2`); o mais curto vem antes (`System.Collections` < `System.Collections.Generic`), e o `global::` conta como a parte `global`. O alias compara pelo nome dele, e não pelo alvo.
- Fora: a lista com diretiva de pré-processador (`#region`, `#pragma`, `#if`) entre os usings, que o formatador também não ordena, o código gerado e o par `C`/`C<T>` de mesmo nome, em que o comparador do Roslyn não define a ordem.
- Corrige: o "Remove and Sort Usings" da IDE ou o `dotnet format style`.
- O `OrdemUsings` porta a ordem dos comparadores do Roslyn, que são internos ao Workspaces: mudar uma das opções do `.editorconfig` pede mudar o `OrdemUsings`.
- Por quê: o build não conferia a ordem, e o `dotnet format style` custava um passo de ~22 s no CI, no `pre-push` e na `revisar-mudanca`.

## CF0009

**Nome de teste no formato `Metodo_Quando_Cenario_Deve_Resultado`**, ou `Metodo_Deve_Resultado` quando não há cenário. Vale para todo método com `[Fact]`, `[Theory]` ou um atributo que derive deles, e confere o nome com `^[A-Z][A-Za-z0-9]*(_Quando_[A-Za-z0-9]+)?_Deve_[A-Za-z0-9]+$`.

- O resto da regra (um comportamento por teste, sem relógio real) está no [guia de testes](../../docs/testes-com-autofixture.md#nome-do-teste).
- Por quê: o formato fixo deixa ler o método, o cenário e o resultado na lista de testes, sem abrir o código.

## CF0009b

**Nada de `Result` como sufixo de tipo**, que se confunde com o do CSharpFunctionalExtensions. O sufixo diz a camada: `Dto` na Application, `Request` e `Response` na WebApi, `ParaModelo` na fronteira com o modelo (`src/ControleFinanceiro.Application/IA/CLAUDE.md`), e nenhum no domínio (`src/CLAUDE.md`, "Nomes").

- Vale para classe, struct, record, interface, enum e delegate; o tipo chamado só `Result` fica de fora.
- Por quê: o `NomesCamadaTests` confere os sufixos só na Application e no Domain, e não alcança a WebApi.

## CF0007

**Argumentos irmãos no mesmo grau.** Quando uma chamada quebra os argumentos em linhas, nenhum fica na linha dela, e eles vão todos juntos numa linha só ou cada um numa linha própria, na mesma coluna, um nível (4 espaços) abaixo da linha da chamada. O `.Select` de um argumento vai mais um nível abaixo dele, e isso o analisador não confere.

- A lista conta como quebrada quando algum argumento começa fora da linha do `(`. O argumento que só se estende por várias linhas, como uma lambda com bloco ou uma coleção, não a quebra; o que vem depois dele numa linha nova, sim.
- Por quê: com os argumentos em graus diferentes, o leitor não vê quais são irmãos e quais pertencem a uma chamada de dentro.

## CF0011

**Argumento literal vai nomeado.** Numa chamada de mais de um argumento, o `null`, o booleano, o número (com sinal ou não) e a coleção vazia `[]` levam o nome do parâmetro: `parceladas: []`, `cartao: null`, `ordinal: 1`. Vale para método, construtor, `base(...)` e `this(...)`, inclusive a chamada que vai dentro de uma asserção. Vai sem nome o argumento que já diz o seu papel: a variável, o texto e o `new` cujo tipo o diz (`new PagamentosFaturas(...)`).

- Fora: a chamada de um argumento só (`AddDays(1)`, `IsRequired(false)`), os construtores de `DateOnly`, `DateTime`, `DateTimeOffset` e `TimeOnly`, os `Throw*` das `Argument*Exception` (`ThrowIfLessThan(ordinal, 1)`), a lista de um `params`, o `TheoryData.Add`, a criação de um SmartEnum, os atributos, a chamada pendurada numa cadeia com `Should()` (`Should().Be(850m)`) e a chamada de um delegate, cujos parâmetros não têm nome que diga o papel.
- O argumento único cujo papel o nome do método não diz, como `Pagar(true)`, escapa do analisador e fica com o `revisor-convencoes`.
- Por quê: o literal sozinho não diz o que representa, e o nome do parâmetro diz.

## CF0012

**Para desembrulhar nullable, o tipo no padrão**: `x is IdCartao idCartao`, e não `x is { } idCartao`. Vale para o `is` e para o `switch`.

- Fora: o `{ }` sem variável (`x is { }`) e o padrão com propriedades.
- Por quê: o tipo no padrão diz o que sai dele, e o `{ }` obriga o leitor a deduzi-lo.

## CF0013

**Sem `.Value` onde o operador implícito já basta.** O `SimpleValueObject<T>` e o SmartEnum têm operador implícito para o valor, e o `x` sozinho serve onde o `x.Value` daria o mesmo resultado: `quantidade + 2`, `int codigo = tipo;`, `Rota(idUsuario, layout)`, `Layout = layout`.

- Para saber se o resultado é o mesmo, o analisador troca o `x.Value` pelo `x` e confere se o compilador escolhe o mesmo método ou operador e chega ao mesmo tipo. Por isso o `.Value` fica no `var`, no `object`, no genérico que inferiria o value object e no `"Tipo " + tipo.Value`, em que o `x` sozinho iria como `object`.
- Na interpolação, que chama o `ToString()`, só o `SimpleValueObject<T>` dispensa o `.Value` (`{sufixo}`). O `ToString()` do SmartEnum devolve o `Name`: o SmartEnum sem `.Value` serve para citá-lo pelo nome, e o `{layout.Value}`, para citar o valor.
- Fora: o `x.Value` que é a origem de outro acesso (`sufixo.Value.Length`), o que está numa expression tree, porque o EF não traduz a chamada ao operador implícito numa query nem no `HasConversion`, e o do corpo de um operador de conversão, onde a conversão implícita se define.
- Por quê: o `.Value` abre o value object sem necessidade, e o leitor procura um motivo que não existe.

## CF0014

**Tipo sem membros vai sem corpo**: `public static class WorkerAssemblyMarker;`, e não com `{ }`. Vale para classe, struct, interface, record e record struct, inclusive o record com parâmetros (`record R(int A);`), o `partial` e o tipo aninhado.

- Fora: o enum, que não admite a forma sem corpo, e o corpo com comentário ou diretiva, dentro das chaves ou entre o cabeçalho e o `{`, que costuma marcar um tipo que ainda vai ganhar membros.
- Por quê: o `{ }` vazio ocupa duas linhas sem dizer nada, e a forma com `;` diz de cara que o tipo não tem membros.

## CF0015

**Id na API pública do domínio é o tipo Vogen, nunca um primitivo.** Aponta o membro público ou protegido cujo nome é de id e cujo tipo é `Guid`, `long`, `int` ou `string`, também anulável, em array ou como argumento genérico (`IEnumerable<Guid>`, `Result<long>`): o tipo da propriedade ou do campo, o retorno do método e o parâmetro de método, operador ou construtor. Nome de id é `Id`, o que termina em `Id` (`CartaoId`) e o que começa por `Id` seguido de maiúscula (`IdUsuario`, `idExterno`), também no plural (`Ids`, `IdsCartoes`); `Identificador` e `Identificacao` não são.

- Só no Domain: vem desligado e o `.editorconfig` o liga na seção `[src/ControleFinanceiro.Domain/**.cs]`. Na WebApi, o `Request` com `Guid` é legítimo.
- Fora: o código gerado (o Vogen), o membro `override` e o parâmetro de método estático de um value object (herdeiro de `ValueObject`, `ComparableValueObject` ou `SimpleValueObject<T>` do CSharpFunctionalExtensions) que devolve o próprio tipo ou o `Result` dele: a factory que recebe o primitivo, como o `IdentidadeLancamento.Composta(identificador)`. O id Vogen não herda dessas bases: o `From` dele fica de fora por ser gerado, e um método estático escrito à mão na parte `partial` dele é apontado.
- Só vê o nome: o primitivo usado como id sob outro nome (`Guid usuario`) fica com o `revisor-dominio`.
- Por quê: o id Vogen impede trocar o id de um agregado pelo de outro, e a regra 6 do `CLAUDE.md` da raiz só tinha o revisor para cobrá-la.

## CF0016

**O SQL lista as colunas, nunca `SELECT *`.** Aponta o texto do código, em literal comum, verbatim, raw ou interpolado, que traz `SELECT *` ou `SELECT t.*`, com ou sem `DISTINCT`, sem contar caixa. No interpolado, cada interpolação conta como um espaço.

- Fora: o `count(*)` e o texto concatenado com `+`, em que cada pedaço é visto sozinho.
- Por quê: com o `*`, uma coluna nova entra calada na consulta, e quem lê o SQL não sabe o que ela traz.

## CF0017

**Valor obrigatório do `Maybe<T>` sai pelo `GetValueOrThrow(exceção)`**, e não por `GetValueOrDefault() ?? throw`: `recorrentes.TryFirst(r => r.Id == id).GetValueOrThrow(new ArgumentException("A recorrente não está na lista.", nameof(recorrentes)))`. Aponta a coalescência com `throw` cuja esquerda é o `GetValueOrDefault()` sem argumento sobre um `Maybe<T>` do CSharpFunctionalExtensions.

- Fora: o `GetValueOrDefault` com valor padrão, a coalescência com um valor no lugar do `throw` e o `GetValueOrDefault()` de outro tipo.
- Por quê: o `?? throw` abre o `Maybe` num nulo só para logo exigir o valor, e o `GetValueOrThrow` diz isso numa chamada só.

## CF0018

**Sinal de uma expressão invertido com `* -1`, e não com um `-` antes.** Inverter o sinal de uma chamada, de uma conversão ou de uma expressão entre parênteses é multiplicá-la por -1: `(valor + 1m) * -1`, e não `-(valor + 1m)`.

- Fora: o `-` antes de uma variável, isto é, de um nome ou de um acesso a membro (`-valor`, `AddDays(-dias)`, `-lancamento.Valor`), o literal negativo (`-1`, `-150m`) e a subtração. O índice (`-valores[0]`) e o `!` (`-valor!`) contam como expressão, e são apontados.
- Por quê: o `-` colado numa expressão passa despercebido na leitura, e o `* -1` mostra que o sinal dela foi invertido. Na variável, ele fica à vista.
