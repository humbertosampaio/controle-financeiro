# 0001 — A transferência própria é reconhecida pelo titular e pelo banco das duas pontas

- **Situação:** Aceita; a regra do par está em vigor desde a #427, e refazer a desfeita (item 7) fica para a #428
- **Data:** 2026-12-31
- **Decidida por:** dono do repositório, com o Claude na análise
- **Relacionadas:** #11 (a regra original), #29 (validação da Pluggy), #255 (o leitor da Pluggy), #22 (fechada por esta decisão), #363 (as empresas do usuário)
- **Modelo:** as regras em vigor estão em [modelo-de-dominio.md](../modelo-de-dominio.md)

> **Nota de 2027-01-01 (#427).** A implementação mudou ou deixou mais precisos três pontos da decisão:
>
> 1. O empate equilibrado (item 4) é decidido pela proximidade das datas: vence a combinação com a menor soma dos dias entre a saída e a entrada de cada par. Se outra combinação empata na soma e descreve outros movimentos, os pares continuam candidatos. É o que acontece na mesma data com duas contas de cada lado; com as saídas, ou as entradas, todas de uma conta só, qualquer combinação descreve os mesmos movimentos, e eles são registrados.
> 2. O par com os mesmos dados de um desfeito (item 7), a mesma conta, data, valor e contraparte de cada lado, não é registrado nem listado como candidato. Sem isso, desfazer as transferências de um empate faria a regra registrar os pares cruzados. Pelo mesmo motivo, o par desfeito continua na disputa do item 1, sem ser registrado: desfazer duas transferências de dias vizinhos também não registra as cruzadas.
> 3. O par possível (item 3) aceita até 5 dias corridos entre as datas, e não 3, para cobrir o fim de semana emendado com feriado. O temor de aumentar os empates perdeu força com a prova das contrapartes e o desempate pelas datas.

## Em resumo

A transferência entre duas contas do usuário é reconhecida pelo que o banco informa, o titular e o banco de quem paga e de quem recebe, e não pelo nome do usuário no texto da transação. O dado sempre veio do Open Finance, mas a importação o descartava. Com ele, a regra decide sozinha os casos que ficavam em dúvida, sem agente. A regra do nome sai por inteiro: sem o dado do banco, nada é inferido, e o par fica para o usuário.

## Contexto

O dinheiro que sai de uma conta do usuário e entra em outra aparece duas vezes, uma em cada extrato, e não é receita nem despesa. O sistema precisa ligar as duas pontas num par.

Errar tem custos diferentes para cada lado:

- **Deixar de reconhecer** deixa uma saída sem explicação, que pode virar despesa por engano.
- **Reconhecer o que não é** esconde uma despesa de verdade, e ninguém percebe. Pagar um terceiro e receber o mesmo valor em poucos dias é plausível.

Por isso o valor igual e a data próxima não bastam: falta uma prova de que as duas pontas são da mesma pessoa.

## Como chegamos aqui

### A primeira forma: o nome no texto

A #11 usou como prova o nome do usuário no texto da transação. O par é registrado sozinho quando é único, a saída traz o nome completo e a entrada a confirma, também pelo nome ou pela mesma data. Os outros pares possíveis ficam como candidatos.

Fazia sentido com o que se sabia:

- A conta não guarda o titular, e o usuário não guarda o CPF. O plano registrou o nome como "a única evidência de titularidade gravada".
- O campo da Pluggy com pagador e recebedor, o `paymentData`, já tinha sido avaliado na #29 e deixado de fora na #255. A pergunta daquela avaliação era outra: se ele dizia o **nome** de quem recebeu, para reconhecer o beneficiário. Boa parte das saídas não trazia nome nele, o texto do banco servia melhor, e o campo inteiro deixou de ser lido.
- O plano da #11 pôs a leitura do `paymentData` fora do escopo, sem perguntar se ele provava o titular.
- A #22 ficou reservada para o agente avaliar os candidatos que sobrassem e para trazer a confirmação deles, que também refaria uma transferência desfeita.

### O que percebemos

1. **O banco nem sempre escreve o nome.** Havia transferências legítimas em que a saída não trazia nenhuma palavra do nome do usuário, e a regra as recusava de propósito.
2. **Transferências iguais no mesmo dia empatam.** A regra recusa o empate, mesmo quando qualquer combinação dá o mesmo resultado.
3. **O candidato não tinha saída.** Dava para listá-lo, mas confirmá-lo dependia da #22, ainda não feita.
4. **A pergunta certa veio antes de a #22 começar.** O dono questionou se valia gastar tokens com o que uma regra poderia decidir e, depois, por que não usar as próprias contas, que o Open Finance já conhece. Só então o `paymentData` foi olhado com essa pergunta, e não mais com a do nome.

O erro da primeira forma não foi a regra, e sim a premissa: "a única evidência gravada" era verdade no banco de dados, mas não na origem. O descarte do campo, feito por um motivo que não tinha a ver com transferências, foi repetido em dois planos sem a pergunta sobre o titular: no da #11, como item fora do escopo, e no da #363, que o reavaliou só para reconhecer empresas.

## Decisão

1. **Mesmo titular.** Na leitura da Pluggy, o documento do pagador é comparado com o do recebedor da mesma transação. Iguais, a transação é entre contas da mesma pessoa. A comparação dispensa saber o CPF do usuário.
2. **Banco da outra ponta.** O código do banco do outro lado diz qual conta conectada é a outra ponta. Sem isso, o titular igual não distingue uma conta conectada de uma que o usuário não conectou.
3. **O par continua sendo procurado.** Titular e banco dizem que a transação é uma transferência própria, mas não qual entrada corresponde a qual saída. Isso ainda vem do valor, da data próxima e das contas diferentes.
4. **O empate equilibrado é registrado.** Com tantas saídas quanto entradas, todas na mesma data e com a mesma prova, qualquer combinação descreve os mesmos movimentos. O empate com quantidades ou datas diferentes continua candidato: falta uma ponta, ou as combinações já não descrevem os mesmos movimentos.
5. **A regra do nome sai.** Quando o banco não informa o titular ou o banco da outra ponta, o par continua candidato, e quem decide é o usuário. O caso não apareceu no histórico conferido: não justifica manter uma segunda regra, que ainda por cima infere.
6. **A confirmação manual espera o primeiro caso.** Até lá, o candidato é listado, mas nenhuma rota o confirma. Construí-la agora seria código para uma situação ainda não vista.
7. **Desfazer ganha volta.** O usuário pode refazer a transferência que desfez, se nenhuma das pontas tiver sido usada em outra coisa. A volta viria com a #22 e, sem ela, quem desfizesse por engano ficaria com a saída solta. A regra continua sem refazer sozinha o par desfeito.
8. **O documento do `paymentData` não é gravado.** Só o resultado da comparação e o banco da outra ponta interessam. O documento e o número da conta que vêm nesse campo não vão para o banco de dados, para o log nem para o modelo. O texto da transação é outro caso: é gravado como o banco o escreve e pode trazer um documento, e o que dele chega ao modelo segue o [`CLAUDE.md` da `Application/IA`](../../src/ControleFinanceiro.Application/IA/CLAUDE.md).

## Alternativas descartadas

| Alternativa | Por que não |
|---|---|
| **O agente avaliar os candidatos** (a #22) | Ele receberia só descrição, valor e data, quase o mesmo que a regra já usava: gastaria tokens para dar um palpite sobre algo que o banco informa. Mandar o documento a ele quebraria a regra de o modelo receber o mínimo |
| **Confirmar à mão todos os candidatos**, sem mudar a regra | Pede ao usuário uma resposta que o dado já tem. Fica só para o par que nem o dado decidir |
| **Manter a regra do nome como reserva**, para quando o dado faltar | Seriam duas regras a manter e a explicar, e a segunda é justamente a que infere. Ela cobriria um caso que não apareceu no histórico |
| **Aceitar o nome só na entrada**, com a mesma data e sem beneficiário cadastrado na saída | Chegou a ser a recomendada, antes de olharmos o `paymentData`. Resolveria a maior parte dos casos, mas por inferência: um pagamento a alguém ainda não cadastrado, no mesmo dia e valor de uma entrada própria, seria escondido |
| **Comparar o número da conta** da outra ponta com o das contas conectadas | É a prova mais direta em teoria. Na prática, o número falta em parte das transações, e cada banco o escreve de um jeito, com dígitos a menos ou a mais. Serve, no máximo, de desempate entre duas contas do mesmo banco |
| **Usar só o titular** | Não separa a transferência para uma conta conectada da feita para uma conta própria que o usuário não conectou |
| **Guardar o CPF do usuário e comparar com ele** | Gravaria um documento sem necessidade: pagador e recebedor já vêm na mesma transação |
| **Alargar a janela de dias ou relaxar o nome**, aceitando parte das palavras | Aumenta os empates e as coincidências, sem trazer prova nova |

## Consequências

**Melhora**

- Os casos que ficavam em dúvida por falta do nome são decididos por um dado do banco, e não por semelhança de texto.
- O candidato que é de outra pessoa deixa de concorrer com o verdadeiro.
- O reconhecimento não gasta tokens, e a #22 deixa de existir.
- Há uma regra só, e ela não depende de como cada banco escreve o texto nem de como o usuário cadastrou o nome.

**Piora**

- O reconhecimento passa a depender de um campo da Pluggy. Se ele faltar, a transferência não é registrada sozinha, mesmo com o nome do usuário no texto.
- As transações importadas antes não têm o dado, e é preciso preenchê-lo.

**Riscos aceitos**

- Num empate equilibrado, a saída pode ficar ligada à entrada "errada". Nada muda no resultado, porque os movimentos são iguais.
- Um banco que não informe o titular deixa os pares dele sem registro até a confirmação manual existir. O erro é para o lado seguro: a saída fica à vista, sem explicação, e nenhuma despesa é escondida.

## Quando rever

- O usuário conectar duas contas do mesmo banco: o banco deixa de dizer qual é a outra ponta.
- Aparecer um candidato sem o titular ou o banco informado, por mudança da Pluggy ou por um banco novo: aí se constrói a confirmação manual.
- Aparecer um empate com quantidades ou datas diferentes que continue sem solução depois de importadas todas as pontas: também pede a confirmação manual.

## O que levar para outras decisões

Um campo descartado foi descartado **para uma pergunta**. Quando surgir outra pergunta, vale olhar de novo a origem do dado antes de inferir a partir do que foi gravado, e antes de pedir ao agente.
