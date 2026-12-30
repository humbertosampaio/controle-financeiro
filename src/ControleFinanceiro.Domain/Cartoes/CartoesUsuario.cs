using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using System.Collections;

namespace ControleFinanceiro.Domain.Cartoes;

/// <summary>
/// Todos os cartões de um usuário, e só os dele: o lugar das regras entre os cartões, um cartão por banco e final e um
/// só principal vigente por banco. Quem lê os cartões pelo repositório os junta aqui, e quem precisa dos cartões do
/// usuário recebe a coleção, já conferida, em vez de uma lista solta.
/// </summary>
/// <remarks>
/// A coleção reúne a regra, mas não impede duas requisições ao mesmo tempo: o índice único de banco e final e a exclusion
/// constraint <c>EX_cartoes_principal_banco</c> são a rede no banco.
/// </remarks>
public sealed class CartoesUsuario : IReadOnlyCollection<Cartao>
{
    private readonly List<Cartao> _cartoes;
    private readonly List<Cartao> _criados = [];

    /// <summary>O dono de todos os cartões.</summary>
    public IdUsuario IdUsuario { get; }

    /// <summary>Os cartões que a coleção criou desde que foi montada, que quem a usa ainda precisa gravar.</summary>
    public IReadOnlyList<Cartao> Criados => _criados;

    public int Count => _cartoes.Count;

    /// <summary>O cartão com o id de um agregado já gravado. Para o id que pode não ser do usuário, há o <see cref="Obter"/>.</summary>
    /// <exception cref="ArgumentException">Quando o cartão não está na coleção: é bug de quem chama.</exception>
    public Cartao this[IdCartao idCartao] =>
        Obter(idCartao).GetValueOrThrow(new ArgumentException("O cartão não está na coleção.", nameof(idCartao)));

    /// <summary>
    /// Confere que os cartões são do usuário e que nenhum banco tem dois com o mesmo final nem mais de um principal.
    /// </summary>
    /// <param name="cartoes">Todos os cartões do usuário, como o repositório os lista.</param>
    /// <exception cref="ArgumentException">
    /// Quando um cartão é de outro usuário ou um banco tem dois com o mesmo final ou dois principais: os três são bug de
    /// quem chama, e o banco recusa o final e o principal repetidos.
    /// </exception>
    public CartoesUsuario(IdUsuario idUsuario, IEnumerable<Cartao> cartoes)
    {
        List<Cartao> cartoesUsuario = cartoes.ToList();
        cartoesUsuario.ConferirDono(idUsuario, nameof(cartoes));

        bool existeFinalRepetido = cartoesUsuario
            .Exists(cartao => cartoesUsuario.Count(c => c.PossuiBancoESufixo(cartao.Banco, cartao.Sufixo)) > 1);

        if (existeFinalRepetido)
            throw new ArgumentException("Um banco tem mais de um cartão com o mesmo final.", nameof(cartoes));

        bool bancoComDoisPrincipais = cartoesUsuario
            .Where(c => c.EhPrincipal)
            .GroupBy(c => c.Banco)
            .Any(principais => principais.Count() > 1);

        if (bancoComDoisPrincipais)
            throw new ArgumentException("Um banco tem mais de um cartão principal.", nameof(cartoes));

        IdUsuario = idUsuario;
        _cartoes = cartoesUsuario;
    }

    /// <summary>
    /// Confere que a coleção é do usuário. A coleção de outro usuário é bug de quem chama, e não falha prevista.
    /// </summary>
    /// <param name="nomeParametro">O nome do parâmetro que recebeu a coleção, para a exceção apontá-lo.</param>
    /// <exception cref="ArgumentException">Quando a coleção é de outro usuário.</exception>
    public void ConferirDono(IdUsuario idUsuario, string nomeParametro)
    {
        if (IdUsuario != idUsuario)
            throw new ArgumentException("Os cartões são de outro usuário.", nomeParametro);
    }

    /// <summary>
    /// O cartão que o usuário cadastra, com o ciclo e o papel dele, que entra na coleção. O cartão novo que é principal
    /// substitui o principal vigente do banco.
    /// </summary>
    public Result<Cartao, Erro> Criar(Banco banco, SufixoCartao sufixo, CicloFatura cicloFatura, PapelCartao papel)
    {
        if (ObterDoFinal(banco, sufixo).HasValue)
            return new ErroCartaoJaCadastrado(banco, sufixo);

        if (papel == PapelCartao.Principal)
            SubstituirPrincipal(banco, OrigemPapelCartao.Usuario);

        Cartao cartao = Cartao.Criar(IdUsuario, banco, sufixo, cicloFatura, OrigemCicloFatura.Usuario, papel, OrigemPapelCartao.Usuario);
        Adicionar(cartao);

        return cartao;
    }

    /// <summary>
    /// A correção do papel pelo usuário, que passa a ser a origem dele. O cartão que vira principal substitui o principal
    /// vigente do banco.
    /// </summary>
    /// <exception cref="ArgumentException">Quando o cartão não está na coleção.</exception>
    public void AlterarPapel(Cartao cartao, PapelCartao papel)
    {
        if (!_cartoes.Contains(cartao))
            throw new ArgumentException("O cartão não está entre os cartões do usuário.", nameof(cartao));

        if (papel == PapelCartao.Principal && !cartao.EhPrincipal)
            SubstituirPrincipal(cartao.Banco, OrigemPapelCartao.Usuario);

        cartao.AlterarPapel(papel, OrigemPapelCartao.Usuario);
    }

    /// <summary>
    /// A correção do ciclo pelo usuário, que passa a ser a origem dele, em todos os finais da mesma fatura do cartão
    /// (<see cref="Cartao.EhDaMesmaFaturaQue"/>): corrigir um final só o tiraria da fatura dos outros.
    /// </summary>
    /// <exception cref="ArgumentException">Quando o cartão não está na coleção.</exception>
    public void AlterarCicloFatura(Cartao cartao, CicloFatura ciclo)
    {
        if (!_cartoes.Contains(cartao))
            throw new ArgumentException("O cartão não está entre os cartões do usuário.", nameof(cartao));

        // Junta antes de trocar: com o ciclo novo, o cartão deixaria de ser da mesma fatura dos outros finais.
        Cartao[] cartoesMesmaFatura = _cartoes
            .Where(c => c.EhDaMesmaFaturaQue(cartao))
            .ToArray();

        foreach (Cartao cartaoMesmaFatura in cartoesMesmaFatura)
            cartaoMesmaFatura.AlterarCicloFatura(ciclo);
    }

    /// <summary>
    /// Os cartões cujo ciclo da fatura o usuário ainda não confirmou (<see cref="Cartao.CicloFaturaAguardaConfirmacao"/>),
    /// por banco e final. Corrigido o ciclo, o cartão e os finais da mesma fatura saem da lista.
    /// </summary>
    public IReadOnlyList<Cartao> ListarCicloFaturaAConfirmar()
    {
        return _cartoes
            .Where(c => c.CicloFaturaAguardaConfirmacao)
            .OrderBy(c => c.Banco)
            .ThenBy(c => c.Sufixo)
            .ToArray();
    }

    /// <summary>O cartão com o id; vazio quando ele não é do usuário.</summary>
    public Maybe<Cartao> Obter(IdCartao idCartao) =>
        _cartoes.TryFirst(c => c.Id == idCartao);

    /// <summary>O principal vigente do banco, o dono do pagamento da fatura; vazio quando o banco não tem.</summary>
    public Maybe<Cartao> ObterPrincipal(Banco banco) =>
        _cartoes.TryFirst(c => c.Banco == banco && c.EhPrincipal);

    /// <summary>O cartão com o final no banco, o que a prévia usa para marcar os finais já cadastrados.</summary>
    public Maybe<Cartao> ObterDoFinal(Banco banco, SufixoCartao sufixo) =>
        _cartoes.TryFirst(c => c.PossuiBancoESufixo(banco, sufixo));

    /// <summary>
    /// Os cartões que entram na importação da fatura: o de cada final, criando os que faltam (<see cref="Criados"/>), com
    /// o papel que a fonte dá a cada final (<see cref="CartaoOpenFinance.ObterPapel"/>), e, quando a fatura traz o
    /// pagamento da fatura anterior, o principal vigente do banco, que o guarda. O principal da fonte também é criado,
    /// mesmo sem compra na fatura. Falha com <see cref="ErroCartaoPrincipalNaoDefinido"/> quando a fatura traz o pagamento
    /// e o banco não tem principal.
    /// </summary>
    /// <remarks>
    /// <para>
    /// O cartão novo nasce com o <paramref name="cicloCartoesNovos"/>; o ciclo do cartão que já existe não muda.
    /// </para>
    /// <para>
    /// No cartão que já existe, o papel de principal ou de adicional da fonte substitui o que a importação tinha dado, e
    /// o principal anterior vira substituído. O papel que o usuário definiu não muda, e o principal que ele definiu também
    /// não é substituído: o final que a fonte diz ser o principal fica a classificar.
    /// </para>
    /// </remarks>
    /// <param name="cartaoOpenFinance">A conta-cartão da fonte, do banco da fatura.</param>
    /// <param name="cicloCartoesNovos">O ciclo dos cartões criados agora, o das faturas do cartão (<see cref="CicloFatura.Estimar"/>).</param>
    /// <exception cref="ArgumentException">Quando a conta-cartão é de outro banco.</exception>
    public Result<CartoesFatura, Erro> ObterOuCriarCartoesFatura(CartaoOpenFinance cartaoOpenFinance, FaturaOpenFinance fatura, CicloEstimado cicloCartoesNovos)
    {
        if (cartaoOpenFinance.Banco != fatura.Banco)
            throw new ArgumentException("A conta-cartão é de outro banco.", nameof(cartaoOpenFinance));

        IEnumerable<SufixoCartao> sufixos = cartaoOpenFinance.SufixoPrincipal is SufixoCartao sufixoPrincipal
            ? fatura.Sufixos.Append(sufixoPrincipal).Distinct()
            : fatura.Sufixos;

        foreach (SufixoCartao sufixo in sufixos)
        {
            PapelCartao papel = ObterPapelFonte(cartaoOpenFinance, sufixo);
            Maybe<Cartao> existente = ObterDoFinal(fatura.Banco, sufixo);

            if (existente.HasValue)
                AplicarPapelFonte(existente.Value, papel);
            else
                CriarDaFonte(fatura.Banco, sufixo, papel, cicloCartoesNovos);
        }

        Cartao[] cartoesFinais = fatura.Sufixos
            .Select(sufixo => ObterDoFinal(fatura.Banco, sufixo).Value)
            .ToArray();

        if (fatura.PagamentosAnteriores.Count == 0)
            return new CartoesFatura(cartoesFinais, Maybe<Cartao>.None);

        Maybe<Cartao> principal = ObterPrincipal(fatura.Banco);

        if (principal.HasNoValue)
            return ErroCartaoPrincipalNaoDefinido.Instancia;

        IReadOnlyList<Cartao> cartoes = cartoesFinais.Contains(principal.Value) ? cartoesFinais : [.. cartoesFinais, principal.Value];

        return new CartoesFatura(cartoes, principal);
    }

    /// <summary>
    /// Os cartões já cadastrados que a importação da fatura usaria (<see cref="ObterOuCriarCartoesFatura"/>), sem criar
    /// nenhum: o de cada final que tem cartão e, quando a fatura traz o pagamento da fatura anterior, o principal vigente
    /// do banco. O final sem cartão fica de fora, assim como o principal que o banco não tem.
    /// </summary>
    public IReadOnlyList<Cartao> ListarCadastradosFatura(FaturaOpenFinance fatura)
    {
        Maybe<Cartao> principalDonoPagamento = fatura.PagamentosAnteriores.Count > 0
            ? ObterPrincipal(fatura.Banco)
            : Maybe<Cartao>.None;

        return _cartoes
            .Where(c => fatura.Sufixos.Any(sufixo => c.PossuiBancoESufixo(fatura.Banco, sufixo)) || principalDonoPagamento == c)
            .ToArray();
    }

    /// <summary>
    /// A fatura lida da fonte com os cartões do usuário que constam nela: os já cadastrados que a importação dela usaria
    /// (<see cref="ListarCadastradosFatura"/>) e os da mesma fatura que eles, com o vencimento exato que ela traz.
    /// </summary>
    public FaturaCartao ObterFaturaCartao(FaturaOpenFinance fatura) =>
        FaturaCartao.Importada(fatura.Banco, ListarCadastradosFatura(fatura), this, fatura.Vencimento);

    public IEnumerator<Cartao> GetEnumerator() => _cartoes.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>
    /// O papel da fonte para o final, menos o de principal quando o banco tem outro principal definido pelo usuário: aí o
    /// final fica a classificar.
    /// </summary>
    private PapelCartao ObterPapelFonte(CartaoOpenFinance cartaoOpenFinance, SufixoCartao sufixo)
    {
        PapelCartao papel = cartaoOpenFinance.ObterPapel(sufixo);

        if (papel != PapelCartao.Principal)
            return papel;

        bool principalUsuario = ObterPrincipal(cartaoOpenFinance.Banco)
            .Map(principal => principal.Sufixo != sufixo && principal.OrigemPapel == OrigemPapelCartao.Usuario)
            .GetValueOrDefault();

        return principalUsuario ? PapelCartao.AClassificar : papel;
    }

    /// <summary>
    /// O principal ou o adicional da fonte no cartão cujo papel veio da importação. O papel a classificar não diz nada, e
    /// o cartão fica como está: o principal substituído também não aparece como principal nem como adicional na fonte.
    /// </summary>
    private void AplicarPapelFonte(Cartao cartao, PapelCartao papel)
    {
        if (papel == PapelCartao.AClassificar || cartao.OrigemPapel == OrigemPapelCartao.Usuario || cartao.Papel == papel)
            return;

        if (papel == PapelCartao.Principal)
            SubstituirPrincipal(cartao.Banco, OrigemPapelCartao.OpenFinance);

        cartao.AlterarPapel(papel, OrigemPapelCartao.OpenFinance);
    }

    private void CriarDaFonte(Banco banco, SufixoCartao sufixo, PapelCartao papel, CicloEstimado ciclo)
    {
        if (papel == PapelCartao.Principal)
            SubstituirPrincipal(banco, OrigemPapelCartao.OpenFinance);

        Cartao cartao = Cartao.Criar(IdUsuario, banco, sufixo, ciclo.Ciclo, ciclo.Origem, papel, OrigemPapelCartao.OpenFinance);
        Adicionar(cartao);
    }

    private void Adicionar(Cartao cartao)
    {
        _cartoes.Add(cartao);
        _criados.Add(cartao);
    }

    /// <summary>O principal vigente do banco, quando há, vira substituído, com a origem de quem o substituiu.</summary>
    private void SubstituirPrincipal(Banco banco, OrigemPapelCartao origemPapel)
    {
        Maybe<Cartao> principal = ObterPrincipal(banco);

        if (principal.HasValue)
            principal.Value.AlterarPapel(PapelCartao.Substituido, origemPapel);
    }
}
