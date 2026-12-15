using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AliasTextoBeneficiarioNaTransacao : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_transacoes_id_usuario",
            table: "transacoes");

        migrationBuilder.AddColumn<string>(
            name: "alias_texto_beneficiario",
            table: "transacoes",
            type: "text",
            nullable: true);

        // O TextoNormalizado.Criar em SQL, sem a extensão unaccent: espaços repetidos juntos, aparado, sem as marcas
        // combinantes da forma NFD, em maiúsculas e de volta à NFC. Nulo na entrada e no texto que fica vazio.
        migrationBuilder.Sql("""
            UPDATE transacoes
            SET alias_texto_beneficiario = nullif(
                normalize(upper(regexp_replace(
                    normalize(btrim(regexp_replace(CASE tipo WHEN 'conta' THEN contraparte ELSE descricao END, '\s+', ' ', 'g')), NFD),
                    '[\u0300-\u036f]', '', 'g')), NFC),
                '')
            WHERE valor < 0;
            """);

        migrationBuilder.CreateIndex(
            name: "IX_transacoes_id_usuario_alias_texto_beneficiario",
            table: "transacoes",
            columns: new[] { "id_usuario", "alias_texto_beneficiario" });

        migrationBuilder.AddCheckConstraint(
            name: "CK_transacoes_alias_texto_beneficiario",
            table: "transacoes",
            sql: "btrim(alias_texto_beneficiario) <> ''");

        migrationBuilder.AddCheckConstraint(
            name: "CK_transacoes_alias_texto_beneficiario_saida",
            table: "transacoes",
            sql: "(valor < 0 OR alias_texto_beneficiario IS NULL) AND (valor >= 0 OR alias_texto_beneficiario IS NOT NULL OR coalesce(CASE tipo WHEN 'conta' THEN contraparte ELSE descricao END, '') !~ '[[:alnum:]]')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_transacoes_id_usuario_alias_texto_beneficiario",
            table: "transacoes");

        migrationBuilder.DropCheckConstraint(
            name: "CK_transacoes_alias_texto_beneficiario",
            table: "transacoes");

        migrationBuilder.DropCheckConstraint(
            name: "CK_transacoes_alias_texto_beneficiario_saida",
            table: "transacoes");

        migrationBuilder.DropColumn(
            name: "alias_texto_beneficiario",
            table: "transacoes");

        migrationBuilder.CreateIndex(
            name: "IX_transacoes_id_usuario",
            table: "transacoes",
            column: "id_usuario");
    }
}
