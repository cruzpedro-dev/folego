using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Folego.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class GamificacaoECasal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Conquistas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Codigo = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ConquistadaEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Conquistas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Conquistas_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ConvitesParceria",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Codigo = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    ExpiraEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConvitesParceria", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConvitesParceria_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Parcerias",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioAId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    UsuarioBId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    CriadaEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Parcerias", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Parcerias_AspNetUsers_UsuarioAId",
                        column: x => x.UsuarioAId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Parcerias_AspNetUsers_UsuarioBId",
                        column: x => x.UsuarioBId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Desafios",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ParceriaId = table.Column<int>(type: "int", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Modo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Alvo = table.Column<int>(type: "int", nullable: true),
                    Inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    Fim = table.Column<DateOnly>(type: "date", nullable: false),
                    CriadoPorId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Desafios", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Desafios_Parcerias_ParceriaId",
                        column: x => x.ParceriaId,
                        principalTable: "Parcerias",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Conquistas_UsuarioId_Codigo",
                table: "Conquistas",
                columns: new[] { "UsuarioId", "Codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConvitesParceria_Codigo",
                table: "ConvitesParceria",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConvitesParceria_UsuarioId",
                table: "ConvitesParceria",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Desafios_ParceriaId",
                table: "Desafios",
                column: "ParceriaId");

            migrationBuilder.CreateIndex(
                name: "IX_Parcerias_UsuarioAId",
                table: "Parcerias",
                column: "UsuarioAId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Parcerias_UsuarioBId",
                table: "Parcerias",
                column: "UsuarioBId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Conquistas");

            migrationBuilder.DropTable(
                name: "ConvitesParceria");

            migrationBuilder.DropTable(
                name: "Desafios");

            migrationBuilder.DropTable(
                name: "Parcerias");
        }
    }
}
