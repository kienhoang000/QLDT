using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace datn.Migrations
{
    /// <inheritdoc />
    public partial class AddClass : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. TẠO LẠI CỘT ObjectiveScore (Do bạn đã xóa dưới DB nên cần lệnh này để bù lại)
            migrationBuilder.AddColumn<double>(
                name: "ObjectiveScore",
                table: "ExamResults",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            // 2. Thêm trường liên kết lớp học vào bảng tài khoản
            migrationBuilder.AddColumn<int>(
                name: "ClassId",
                table: "Accounts",
                type: "int",
                nullable: true);

            // 3. Tạo bảng danh mục Lớp học (Class)
            migrationBuilder.CreateTable(
                name: "Class",
                columns: table => new
                {
                    ClassId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClassName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Class", x => x.ClassId);
                });

            // 4. Tạo bảng trung gian phân công Giáo viên dạy Lớp (TeacherClass)
            migrationBuilder.CreateTable(
                name: "TeacherClass",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TeacherId = table.Column<int>(type: "int", nullable: false),
                    ClassId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeacherClass", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeacherClass_Accounts_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "Accounts",
                        principalColumn: "AccountId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TeacherClass_Class_ClassId",
                        column: x => x.ClassId,
                        principalTable: "Class",
                        principalColumn: "ClassId",
                        onDelete: ReferentialAction.Cascade);
                });

            // 5. Tạo các chỉ mục tối ưu tốc độ truy vấn
            migrationBuilder.CreateIndex(
                name: "IX_Accounts_ClassId",
                table: "Accounts",
                column: "ClassId");

            migrationBuilder.CreateIndex(
                name: "IX_TeacherClass_ClassId",
                table: "TeacherClass",
                column: "ClassId");

            migrationBuilder.CreateIndex(
                name: "IX_TeacherClass_TeacherId",
                table: "TeacherClass",
                column: "TeacherId");

            // 6. Thiết lập ràng buộc khóa ngoại giữa sinh viên và lớp
            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_Class_ClassId",
                table: "Accounts",
                column: "ClassId",
                principalTable: "Class",
                principalColumn: "ClassId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_Class_ClassId",
                table: "Accounts");

            migrationBuilder.DropTable(
                name: "TeacherClass");

            migrationBuilder.DropTable(
                name: "Class");

            migrationBuilder.DropIndex(
                name: "IX_Accounts_ClassId",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "ObjectiveScore",
                table: "ExamResults");

            migrationBuilder.DropColumn(
                name: "ClassId",
                table: "Accounts");
        }
    }
}