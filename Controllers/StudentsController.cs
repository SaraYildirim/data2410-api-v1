using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using data2410_api_v1.Models;
using SQLitePCL;

namespace data2410_api_v1.Controllers;

[ApiController]
[Route("api/[controller]")]
public class StudentsController(IConfiguration config) : ControllerBase
{
    private readonly string _connectionString = config.GetConnectionString("DefaultConnection")!;

    private static string GetGrade(int marks) => marks switch
    {
        >= 90 => "A",
        >= 80 => "B",
        >= 60 => "C",
        _ => "D"
    };

    [HttpGet]
    public async Task<ActionResult<List<Student>>> GetAll()
    {
        var students = new List<Student>();

        using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = new SqliteCommand("SELECT Id, Name, Course, Marks, Grade FROM Students", conn);
        using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            students.Add(new Student
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Course = reader.GetString(2),
                Marks = reader.GetInt32(3),
                Grade = reader.IsDBNull(4) ? null : reader.GetString(4)
            });
        }

        return students;
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Student>> GetById(int id)
    {
        using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = new SqliteCommand("SELECT Id, Name, Course, Marks, Grade FROM Students WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);

        using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return NotFound();

        return new Student
        {
            Id = reader.GetInt32(0),
            Name = reader.GetString(1),
            Course = reader.GetString(2),
            Marks = reader.GetInt32(3),
            Grade = reader.IsDBNull(4) ? null : reader.GetString(4)
        };
    }

    [HttpPost]
    public async Task<ActionResult<Student>> Create(Student student)
    {
        using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = new SqliteCommand(
            "INSERT INTO Students (Name, Course, Marks) VALUES (@Name, @Course, @Marks); SELECT last_insert_rowid();", conn);
        cmd.Parameters.AddWithValue("@Name", student.Name);
        cmd.Parameters.AddWithValue("@Course", student.Course);
        cmd.Parameters.AddWithValue("@Marks", student.Marks);

        student.Id = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        return CreatedAtAction(nameof(GetById), new { id = student.Id }, student);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, Student updated)
    {
        using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = new SqliteCommand(
            "UPDATE Students SET Name = @Name, Course = @Course, Marks = @Marks WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        cmd.Parameters.AddWithValue("@Name", updated.Name);
        cmd.Parameters.AddWithValue("@Course", updated.Course);
        cmd.Parameters.AddWithValue("@Marks", updated.Marks);

        var rows = await cmd.ExecuteNonQueryAsync();
        return rows == 0 ? NotFound() : NoContent();
    }


    // <----------- Task 1 ------------->
    [HttpPost("calculate-grades")]
    public async Task<ActionResult<List<Student>>> CalculateGrades()
    {
        // Creates an empty list to store students with calculated grades.
        var studentsWithGrade = new List<Student>();

        // Connects to the database and retrieves all students.
        using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync();

        // Selects all students from the database.
        using var cmd = new SqliteCommand(
            "SELECT Id, Name, Course, Marks FROM Students", conn);
        using var reader = await cmd.ExecuteReaderAsync(); // Executes the command and gets a reader to read the results.

        // Loops through each student record retrieved from the database.
        while (await reader.ReadAsync())
        {
            // Creates a stuudent object and adds it to the list of students with calculared grades.
            studentsWithGrade.Add(new Student
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Course = reader.GetString(2),
                Marks = reader.GetInt32(3),
            });
        }

        // Closes the reader after reading all student records.
        reader.Close();

        // Loops through each student in the list
        foreach (var student in studentsWithGrade)
        {
            student.Grade = GetGrade(student.Marks); // Calculates the grade for each student based on their marks using the GetGrade method.

            // Updates the student's grade in the database.
            using var cmd2 = new SqliteCommand(
                "UPDATE Students SET Grade = @Grade WHERE Id = @Id", conn);

            // Adds values    
            cmd2.Parameters.AddWithValue("@Grade", student.Grade);
            cmd2.Parameters.AddWithValue("@Id", student.Id);
            await cmd2.ExecuteNonQueryAsync(); // Updates the stuDents grades in the database.
        }

        // Returns the list of students with calculated grades.
        return studentsWithGrade;
    }

    // <----------- Task 2 ------------->

    [HttpGet("report")]
    public async Task<IActionResult> Report()
    {
        // Create a connection to the SQLite database using the configured connection string
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        // Creates a command to execute SQL queries against the database.
        var cmd = connection.CreateCommand();
        //SQL query to generate the report.
        cmd.CommandText = @"
        SELECT 
            Course,
            COUNT(*) as StudentCount,
            AVG(Marks) as AverageMarks,
            SUM(CASE WHEN Grade = 'A' THEN 1 ELSE 0 END) as A,
            SUM(CASE WHEN Grade = 'B' THEN 1 ELSE 0 END) as B,
            SUM(CASE WHEN Grade = 'C' THEN 1 ELSE 0 END) as C,
            SUM(CASE WHEN Grade = 'D' THEN 1 ELSE 0 END) as D
        FROM Students
        GROUP BY Course;
    ";
        // Executes the query and get a reader to read the results row by row.
        using var reader = await cmd.ExecuteReaderAsync();

        // Creates a list to store the report data.
        var report = new List<object>();
        // Loops through each row in the result set and adds the data to the report list.
        while (await reader.ReadAsync())
        {
            // Adds an anonymous object to the report list containing course name, total students, average marks, and grade distribution.
            report.Add(new
            {
                courseName = reader["Course"],
                totalStudents = reader["StudentCount"],
                averageMarks = reader["AverageMarks"],
                // Grade breakdown for the course
                gradeDistribution = new
                {
                    A = reader["A"],
                    B = reader["B"],
                    C = reader["C"],
                    D = reader["D"]
                }
            });
        }

        return Ok(report);
    }



    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync();

        using var cmd = new SqliteCommand("DELETE FROM Students WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);

        var rows = await cmd.ExecuteNonQueryAsync();
        return rows == 0 ? NotFound() : NoContent();
    }
}
