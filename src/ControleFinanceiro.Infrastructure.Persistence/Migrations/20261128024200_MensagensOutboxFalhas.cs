using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MensagensOutboxFalhas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_mensagens_outbox_tentativas",
                table: "mensagens_outbox");

            migrationBuilder.RenameColumn(
                name: "tentativas",
                table: "mensagens_outbox",
                newName: "falhas");

            migrationBuilder.AddCheckConstraint(
                name: "CK_mensagens_outbox_falhas",
                table: "mensagens_outbox",
                sql: "falhas >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_mensagens_outbox_falhas",
                table: "mensagens_outbox");

            migrationBuilder.RenameColumn(
                name: "falhas",
                table: "mensagens_outbox",
                newName: "tentativas");

            migrationBuilder.AddCheckConstraint(
                name: "CK_mensagens_outbox_tentativas",
                table: "mensagens_outbox",
                sql: "tentativas >= 0");
        }
    }
}
