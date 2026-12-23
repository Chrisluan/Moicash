using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarTransferenciaGerada : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "transferencia_gerada",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    regra_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    entrada_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    lancamento_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    criado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_transferencia_gerada", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_transferencia_gerada_lancamento_tenant_id_entrada_id",
                        columns: x => new { x.tenant_id, x.entrada_id },
                        principalTable: "lancamento",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transferencia_gerada_lancamento_tenant_id_lancamento_id",
                        columns: x => new { x.tenant_id, x.lancamento_id },
                        principalTable: "lancamento",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transferencia_gerada_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transferencia_gerada_transferencia_programada_tenant_id_regr~",
                        columns: x => new { x.tenant_id, x.regra_id },
                        principalTable: "transferencia_programada",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_transferencia_gerada_tenant_id_entrada_id_regra_id",
                table: "transferencia_gerada",
                columns: new[] { "tenant_id", "entrada_id", "regra_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_transferencia_gerada_tenant_id_lancamento_id",
                table: "transferencia_gerada",
                columns: new[] { "tenant_id", "lancamento_id" });

            migrationBuilder.CreateIndex(
                name: "IX_transferencia_gerada_tenant_id_regra_id",
                table: "transferencia_gerada",
                columns: new[] { "tenant_id", "regra_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "transferencia_gerada");
        }
    }
}
