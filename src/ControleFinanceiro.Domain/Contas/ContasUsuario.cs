using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using System.Collections;

namespace ControleFinanceiro.Domain.Contas;

/// <summary>
/// Todas as contas de um usuário, e só as dele: o lugar da regra entre elas, uma conta por banco e final. Quem lê as
/// contas pelo repositório as junta aqui, e quem precisa das contas do usuário recebe a coleção, já conferida, em vez de
/// uma lista solta.
/// </summary>
/// <remarks>
/// A coleção reúne a regra, mas não impede duas requisições ao mesmo tempo: o índice único de banco e final é a rede no
/// banco.
/// </remarks>
public sealed class ContasUsuario : IReadOnlyCollection<ContaBancaria>
{
    private readonly List<ContaBancaria> _contas;

    /// <summary>O dono de todas as contas.</summary>
    public IdUsuario IdUsuario { get; }

    public int Count => _contas.Count;

    /// <summary>Confere que as contas são do usuário e que nenhum banco tem duas com o mesmo final.</summary>
    /// <param name="contas">Todas as contas do usuário, como o repositório as lista.</param>
    /// <exception cref="ArgumentException">
    /// Quando uma conta é de outro usuário ou um banco tem duas com o mesmo final: os dois são bug de quem chama, e o banco
    /// recusa o repetido.
    /// </exception>
    public ContasUsuario(IdUsuario idUsuario, IEnumerable<ContaBancaria> contas)
    {
        List<ContaBancaria> contasUsuario = contas.ToList();
        contasUsuario.ConferirDono(idUsuario, nameof(contas));

        bool existeFinalRepetido = contasUsuario
            .Exists(conta => contasUsuario.Count(c => c.PossuiBancoESufixo(conta.Banco, conta.Sufixo)) > 1);

        if (existeFinalRepetido)
            throw new ArgumentException("Um banco tem mais de uma conta com o mesmo final.", nameof(contas));

        IdUsuario = idUsuario;
        _contas = contasUsuario;
    }

    /// <summary>
    /// A conta que o usuário cadastra, que entra na coleção. Falha com <see cref="ErroContaJaCadastrada"/> quando ele já
    /// tem conta no banco com o final, de qualquer tipo.
    /// </summary>
    public Result<ContaBancaria, Erro> Criar(Banco banco, TipoConta tipo, SufixoConta sufixo)
    {
        if (ObterDoFinal(banco, sufixo).HasValue)
            return new ErroContaJaCadastrada(banco, sufixo);

        return CriarConta(banco, tipo, sufixo);
    }

    /// <summary>
    /// A conta de onde veio um extrato, o que a importação usa: a que o usuário já tem no banco com o final, ou uma nova,
    /// com o banco, o tipo e o final do extrato e o apelido padrão, que entra na coleção. Falha com
    /// <see cref="ErroContaDeOutroTipo"/> quando o usuário tem a conta com outro tipo.
    /// </summary>
    public Result<ContaObtida, Erro> ObterOuCriar(Banco banco, TipoConta tipo, SufixoConta sufixo)
    {
        return ObterDoFinal(banco, tipo, sufixo)
            .Map(conta => conta.TryGetValue(out ContaBancaria? existente)
                ? new ContaObtida(existente, Criada: false)
                : new ContaObtida(CriarConta(banco, tipo, sufixo), Criada: true));
    }

    /// <summary>
    /// A conta do usuário com o banco e o final de um extrato. Vazia quando o usuário não tem conta no banco com o final;
    /// falha com <see cref="ErroContaDeOutroTipo"/> quando a tem, mas de outro tipo.
    /// </summary>
    public Result<Maybe<ContaBancaria>, Erro> ObterDoFinal(Banco banco, TipoConta tipo, SufixoConta sufixo)
    {
        Maybe<ContaBancaria> conta = ObterDoFinal(banco, sufixo);
        if (conta.TryGetValue(out ContaBancaria? existente) && existente.Tipo != tipo)
            return new ErroContaDeOutroTipo(banco, sufixo, existente.Tipo);

        return conta;
    }

    public IEnumerator<ContaBancaria> GetEnumerator() => _contas.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private Maybe<ContaBancaria> ObterDoFinal(Banco banco, SufixoConta sufixo) =>
        _contas.TryFirst(c => c.PossuiBancoESufixo(banco, sufixo));

    private ContaBancaria CriarConta(Banco banco, TipoConta tipo, SufixoConta sufixo)
    {
        ContaBancaria conta = ContaBancaria.Criar(IdUsuario, banco, tipo, sufixo);
        Adicionar(conta);

        return conta;
    }

    private void Adicionar(ContaBancaria conta) => _contas.Add(conta);
}
