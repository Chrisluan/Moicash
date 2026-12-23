using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarPreferencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "preferencia",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    membro_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    painel = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    avisar_vencimentos = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    avisar_por_email = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    antecedencia_dias = table.Column<int>(type: "int", nullable: false),
                    hora = table.Column<int>(type: "int", nullable: false),
                    rev = table.Column<long>(type: "bigint", nullable: false),
                    criado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    excluido_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    criado_por = table.Column<Guid>(type: "binary(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_preferencia", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_preferencia_membro_tenant_id_membro_id",
                        columns: x => new { x.tenant_id, x.membro_id },
                        principalTable: "membro",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_preferencia_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_preferencia_tenant_id_membro_id",
                table: "preferencia",
                columns: new[] { "tenant_id", "membro_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_preferencia_tenant_id_rev",
                table: "preferencia",
                columns: new[] { "tenant_id", "rev" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "preferencia");
        }
    }
}
