using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace datn.Migrations
{
    public partial class AddClassIdToExamsFinalVersion : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 🌟 CHỈ THÊM CỘT CLASSID VÀO BẢNG EXAMS
            migrationBuilder.AddColumn<int>(
                name: "ClassId",
                table: "Exams",
                type: "int",
                nullable: true);

            // TẠO KHÓA NGOẠI NỐI SANG BẢNG CLASS
            migrationBuilder.AddForeignKey(
                name: "FK_Exams_Class_ClassId",
                table: "Exams",
                column: "ClassId",
                principalTable: "Class",
                principalColumn: "ClassId",
                onDelete: ReferentialAction.Cascade);

            // TẠO CHỈ MỤC (INDEX) CHO CỘT CLASSID TRÊN BẢNG EXAMS
            migrationBuilder.CreateIndex(
                name: "IX_Exams_ClassId",
                table: "Exams",
                column: "ClassId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Exams_Class_ClassId",
                table: "Exams");

            migrationBuilder.DropIndex(
                name: "IX_Exams_ClassId",
                table: "Exams");

            migrationBuilder.DropColumn(
                name: "ClassId",
                table: "Exams");
        }
    }
}