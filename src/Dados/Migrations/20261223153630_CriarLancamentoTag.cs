using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarLancamentoTag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "lancamento_tag",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    lancamento_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    tag_id = table.Column<Guid>(type: "binary(16)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lancamento_tag", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_lancamento_tag_lancamento_tenant_id_lancamento_id",
                        columns: x => new { x.tenant_id, x.lancamento_id },
                        principalTable: "lancamento",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lancamento_tag_tag_tenant_id_tag_id",
                        columns: x => new { x.tenant_id, x.tag_id },
                        principalTable: "tag",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lancamento_tag_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_tag_tenant_id_lancamento_id_tag_id",
                table: "lancamento_tag",
                columns: new[] { "tenant_id", "lancamento_id", "tag_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_tag_tenant_id_tag_id",
                table: "lancamento_tag",
                columns: new[] { "tenant_id", "tag_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lancamento_tag");
        }
    }
}
