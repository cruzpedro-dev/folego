using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Folego.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Nutricao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RefeicoesFavoritas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    CriadaEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefeicoesFavoritas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefeicoesFavoritas_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RegistrosAlimentos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Refeicao = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AlimentoId = table.Column<int>(type: "int", nullable: false),
                    Gramas = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: false),
                    RegistradoEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosAlimentos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RegistrosAlimentos_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ItensFavorita",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RefeicaoFavoritaId = table.Column<int>(type: "int", nullable: false),
                    Ordem = table.Column<int>(type: "int", nullable: false),
                    AlimentoId = table.Column<int>(type: "int", nullable: false),
                    Gramas = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ItensFavorita", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ItensFavorita_RefeicoesFavoritas_RefeicaoFavoritaId",
                        column: x => x.RefeicaoFavoritaId,
                        principalTable: "RefeicoesFavoritas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ItensFavorita_RefeicaoFavoritaId",
                table: "ItensFavorita",
                column: "RefeicaoFavoritaId");

            migrationBuilder.CreateIndex(
                name: "IX_RefeicoesFavoritas_UsuarioId",
                table: "RefeicoesFavoritas",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosAlimentos_UsuarioId_Data",
                table: "RegistrosAlimentos",
                columns: new[] { "UsuarioId", "Data" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ItensFavorita");

            migrationBuilder.DropTable(
                name: "RegistrosAlimentos");

            migrationBuilder.DropTable(
                name: "RefeicoesFavoritas");
        }
    }
}
