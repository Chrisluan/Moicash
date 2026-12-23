using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarImportacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "importacao",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    conta_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    chave = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    lancamento_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    criado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_importacao", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_importacao_conta_tenant_id_conta_id",
                        columns: x => new { x.tenant_id, x.conta_id },
                        principalTable: "conta",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_importacao_lancamento_tenant_id_lancamento_id",
                        columns: x => new { x.tenant_id, x.lancamento_id },
                        principalTable: "lancamento",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_importacao_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_importacao_tenant_id_conta_id_chave",
                table: "importacao",
                columns: new[] { "tenant_id", "conta_id", "chave" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_importacao_tenant_id_lancamento_id",
                table: "importacao",
                columns: new[] { "tenant_id", "lancamento_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "importacao");
        }
    }
}
