using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261227192557_Empresas : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "empresas",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                id_usuario = table.Column<Guid>(type: "uuid", nullable: false),
                cnpj = table.Column<string>(type: "character varying(14)", maxLength: 14, nullable: false),
                razao_social = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_empresas", x => x.id);
                table.CheckConstraint("CK_empresas_cnpj", "cnpj ~ '^[0-9A-Z]{12}[0-9]{2}$'");
                table.CheckConstraint("CK_empresas_razao_social", "btrim(razao_social) <> ''");
                table.ForeignKey(
                    name: "FK_empresas_usuarios_id_usuario",
                    column: x => x.id_usuario,
                    principalTable: "usuarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "aliases_empresas",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                texto_original = table.Column<string>(type: "text", nullable: false),
                texto_normalizado = table.Column<string>(type: "text", nullable: false),
                id_empresa = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_aliases_empresas", x => x.id);
                table.CheckConstraint("CK_aliases_empresas_texto_normalizado", "btrim(texto_normalizado) <> ''");
                table.ForeignKey(
                    name: "FK_aliases_empresas_empresas_id_empresa",
                    column: x => x.id_empresa,
                    principalTable: "empresas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_aliases_empresas_id_empresa",
            table: "aliases_empresas",
            column: "id_empresa");

        migrationBuilder.CreateIndex(
            name: "IX_empresas_id_usuario_cnpj",
            table: "empresas",
            columns: new[] { "id_usuario", "cnpj" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "aliases_empresas");

        migrationBuilder.DropTable(
            name: "empresas");
    }
}
