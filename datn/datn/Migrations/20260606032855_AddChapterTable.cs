using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace datn.Migrations
{
    /// <inheritdoc />
    public partial class AddChapterTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // === ĐÃ COMMENT CÁC LỆNH GÂY LỖI TRÊN BẢNG StudentClass ===

            // migrationBuilder.DropPrimaryKey(
            //     name: "PK_StudentClass",
            //     table: "StudentClass");

            // migrationBuilder.DropIndex(
            //     name: "IX_StudentClass_StudentId",
            //     table: "StudentClass");

            // migrationBuilder.DropColumn(
            //     name: "Id",
            //     table: "StudentClass");

            // migrationBuilder.AddPrimaryKey(
            //     name: "PK_StudentClass",
            //     table: "StudentClass",
            //     columns: new[] { "StudentId", "ClassId" });

            // ============================================================

            // 1. Thêm cột ChapterId vào bảng Questions
            migrationBuilder.AddColumn<int>(
                name: "ChapterId",
                table: "Questions",
                type: "int",
                nullable: true);

            // 2. Tạo bảng Chapters mới
            migrationBuilder.CreateTable(
                name: "Chapters",
                columns: table => new
                {
                    ChapterId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ChapterName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SubjectId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chapters", x => x.ChapterId);
                    table.ForeignKey(
                        name: "FK_Chapters_Subjects_SubjectId",
                        column: x => x.SubjectId,
                        principalTable: "Subjects",
                        principalColumn: "SubjectId",
                        onDelete: ReferentialAction.Cascade);
                });

            // 3. Tạo các Index và Khóa ngoại
            migrationBuilder.CreateIndex(
                name: "IX_Questions_ChapterId",
                table: "Questions",
                column: "ChapterId");

            migrationBuilder.CreateIndex(
                name: "IX_Chapters_SubjectId",
                table: "Chapters",
                column: "SubjectId");

            migrationBuilder.AddForeignKey(
                name: "FK_Questions_Chapters_ChapterId",
                table: "Questions",
                column: "ChapterId",
                principalTable: "Chapters",
                principalColumn: "ChapterId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Xóa khóa ngoại, bảng Chapters và cột khi Rollback
            migrationBuilder.DropForeignKey(
                name: "FK_Questions_Chapters_ChapterId",
                table: "Questions");

            migrationBuilder.DropTable(
                name: "Chapters");

            migrationBuilder.DropIndex(
                name: "IX_Questions_ChapterId",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "ChapterId",
                table: "Questions");

            // === ĐÃ COMMENT CÁC LỆNH ROLLBACK GÂY LỖI TRÊN BẢNG StudentClass ===

            // migrationBuilder.DropPrimaryKey(
            //     name: "PK_StudentClass",
            //     table: "StudentClass");

            // migrationBuilder.AddColumn<int>(
            //     name: "Id",
            //     table: "StudentClass",
            //     type: "int",
            //     nullable: false,
            //     defaultValue: 0)
            //     .Annotation("SqlServer:Identity", "1, 1");

            // migrationBuilder.AddPrimaryKey(
            //     name: "PK_StudentClass",
            //     table: "StudentClass",
            //     column: "Id");

            // migrationBuilder.CreateIndex(
            //     name: "IX_StudentClass_StudentId",
            //     table: "StudentClass",
            //     column: "StudentId");

            // ====================================================================
        }
    }
}