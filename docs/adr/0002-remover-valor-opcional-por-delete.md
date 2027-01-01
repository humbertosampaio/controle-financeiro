# 0002 — Remover um valor opcional é um DELETE, e não um PATCH com nulo

- **Situação:** Aceita
- **Data:** 2027-01-01
- **Decidida por:** dono do repositório, com o Claude na análise
- **Relacionadas:** #355 (a categoria do beneficiário), #432 (a primeira rota com a regra)
- **Regra em vigor:** [`CLAUDE.md` da WebApi](../../src/ControleFinanceiro.WebApi/CLAUDE.md)

## Em resumo

O `PATCH` altera só os campos informados, e campo ausente ou nulo não altera nada. Para deixar vazio um valor opcional, há um `DELETE` na sub-rota dele. Assim, um cliente que serializa nulos não apaga um dado sem querer.

## Contexto

Os atributos simples mudam por `PATCH` no recurso. Até a categoria do beneficiário, nenhum campo alterado por essa rota podia voltar a ficar vazio, e a pergunta não existia: o nulo era só a forma de dizer "não mexa".

A categoria do beneficiário é opcional. O usuário a define, a troca e também pode voltar atrás. A API precisa distinguir "não mexa na categoria" de "deixe o beneficiário sem categoria".

Num tipo C# comum, o campo ausente e o campo nulo chegam iguais ao endpoint: os dois viram `null`.

## Decisão

1. **No `PATCH`, ausente e nulo querem dizer o mesmo: não altere.** A requisição sem nenhum valor responde 400, porque não pede nada.
2. **Remover é um `DELETE` na sub-rota do valor.** Responde 204 também quando já não há o que remover, para a chamada poder ser repetida, e 404 só quando o recurso não existe.
3. **A sub-rota diz o que é apagado.** Na categoria do beneficiário, é `DELETE beneficiarios/{idBeneficiario}/associacao-categoria`: o que some é a associação, e a categoria continua existindo. A operação se chama "desassociar" da API ao domínio, pelo mesmo motivo.
4. **A descrição no Swagger diz o que sai e o que continua existindo.**
5. **A regra vale para a API inteira**, e não só para o beneficiário. O `DELETE despesas/{idDespesa}/recorrente` ainda não a segue, e a #435 o ajusta.

## Alternativas descartadas

| Alternativa | Por que não |
|---|---|
| **`PATCH` com `null` explícito**, distinguindo o nulo do ausente | Chegou a ser a forma recomendada: é uma rota só e segue o JSON Merge Patch. Um cliente que serializa todos os campos, como faz o `System.Text.Json` por padrão, mandaria `null` ao só renomear o beneficiário, apagaria a categoria e receberia sucesso. Exigiria também um tipo próprio para saber se o campo veio |
| **`POST` de remoção**, como `.../categoria/remocao` | É uma ação no lugar de um recurso. O `DELETE` já diz que algo sai, e repeti-lo é seguro por definição |
| **`DELETE beneficiarios/{idBeneficiario}/categoria`** | Era a rota planejada. Lida sozinha, parece excluir a categoria do usuário, e a descrição no Swagger não bastava para desfazer a impressão |
| **Um valor especial**, como o id vazio | Dá significado escondido a um valor que o validator recusa em todos os outros lugares |

## Consequências

**Melhora**

- Serializar nulos é inofensivo em qualquer `PATCH` da API.
- Apagar um dado é sempre uma chamada explícita, que se reconhece pelo método e pela rota.

**Piora**

- Cada valor opcional que o usuário pode remover ganha uma rota, com endpoint, validator e testes próprios.
- Trocar um campo e remover outro são duas chamadas, sem transação entre elas.

## Quando rever

- Um recurso juntar vários valores opcionais removíveis, a ponto de as sub-rotas se multiplicarem.
- Uma tela precisar alterar um campo e remover outro de uma vez só, sem aceitar o estado intermediário.
