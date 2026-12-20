using ControleFinanceiro.Domain.Cartoes;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261220023644_PapelCartao : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Os cartões que já existem não têm papel, e a importação seguinte os classifica pela conta-cartão.
        migrationBuilder.AddColumn<int>(
            name: "origem_papel",
            table: "cartoes",
            type: "integer",
            nullable: false,
            defaultValue: OrigemPapelCartao.OpenFinance.Value);

        migrationBuilder.AddColumn<int>(
            name: "papel",
            table: "cartoes",
            type: "integer",
            nullable: false,
            defaultValue: PapelCartao.AClassificar.Value);

        // Por SQL porque o EF não cria exclusion constraint (CartaoConfiguration). O banco do usuário tem no máximo um
        // principal: a mesma regra da CartoesUsuario. É verificada no fim da transação, porque a troca do principal grava o
        // novo e o antigo juntos, numa ordem que o EF escolhe.
        migrationBuilder.Sql($$"""
            ALTER TABLE cartoes ADD CONSTRAINT "EX_cartoes_principal_banco"
                EXCLUDE USING btree (id_usuario WITH =, banco WITH =) WHERE (papel = {{PapelCartao.Principal.Value}})
                DEFERRABLE INITIALLY DEFERRED;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""ALTER TABLE cartoes DROP CONSTRAINT "EX_cartoes_principal_banco";""");

        migrationBuilder.DropColumn(
            name: "origem_papel",
            table: "cartoes");

        migrationBuilder.DropColumn(
            name: "papel",
            table: "cartoes");
    }
}
