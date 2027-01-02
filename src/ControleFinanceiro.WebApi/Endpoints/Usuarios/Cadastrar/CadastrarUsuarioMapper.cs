using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;

public sealed class CadastrarUsuarioMapper : Mapper<CadastrarUsuarioRequest, CadastrarUsuarioResponse, Usuario>
{
    public override Usuario ToEntity(CadastrarUsuarioRequest r) => Usuario.Criar((TextoObrigatorio)r.Nome);

    public override CadastrarUsuarioResponse FromEntity(Usuario e) => new(e.Id);
}