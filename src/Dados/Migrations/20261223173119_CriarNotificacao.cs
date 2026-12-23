using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarNotificacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "notificacao",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    membro_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    tipo = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    titulo = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    texto = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    lida_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    rev = table.Column<long>(type: "bigint", nullable: false),
                    criado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    excluido_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    criado_por = table.Column<Guid>(type: "binary(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notificacao", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_notificacao_membro_tenant_id_membro_id",
                        columns: x => new { x.tenant_id, x.membro_id },
                        principalTable: "membro",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_notificacao_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_notificacao_tenant_id_membro_id_tipo_data",
                table: "notificacao",
                columns: new[] { "tenant_id", "membro_id", "tipo", "data" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notificacao_tenant_id_rev",
                table: "notificacao",
                columns: new[] { "tenant_id", "rev" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notificacao");
        }
    }
}
