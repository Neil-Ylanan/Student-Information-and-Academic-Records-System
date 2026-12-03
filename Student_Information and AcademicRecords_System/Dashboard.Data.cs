using Npgsql;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

namespace Student_Information_and_AcademicRecords_System
{
    public partial class Dashboard
    {
        const string DbSchoolYear = "2026-2027";
        const int DbSemester = 1;

        const string SqlLoadPrograms = @"
            SELECT program_code, program_name, CASE WHEN is_active THEN 'Active' ELSE 'Inactive' END
            FROM programs ORDER BY program_id";

        const string SqlLoadSubjects = @"
            SELECT sub.subject_code, sub.subject_title, sub.units, sub.year_level, sub.semester,
                   COALESCE(p.program_code, 'ALL')
            FROM subjects sub
            LEFT JOIN programs p ON p.program_id = sub.program_id
            WHERE sub.is_active
            ORDER BY sub.subject_id";

        const string SqlLoadStudents = @"
            SELECT s.student_no, s.last_name, s.first_name, COALESCE(s.middle_name, ''),
                   to_char(s.birth_date, 'YYYY-MM-DD'), s.sex, s.address,
                   COALESCE(s.contact_number, ''), s.guardian_name, s.guardian_contact,
                   s.civil_status, p.program_code, s.year_level, s.status,
                   COALESCE((SELECT SUM(sub.units)
                             FROM enrollments e
                             JOIN enrollment_subjects es ON es.enrollment_id = e.enrollment_id
                             JOIN subjects sub ON sub.subject_id = es.subject_id
                             WHERE e.student_id = s.student_id
                               AND e.school_year = @sy AND e.semester = @sem), 0),
                   EXISTS (SELECT 1 FROM enrollments e
                           WHERE e.student_id = s.student_id
                             AND e.school_year = @sy AND e.semester = @sem)
            FROM students s
            JOIN programs p ON p.program_id = s.program_id
            ORDER BY s.student_id";

        const string SqlLoadRecentEnrollments = @"
            SELECT s.student_no
            FROM enrollments e JOIN students s ON s.student_id = e.student_id
            WHERE e.school_year = @sy AND e.semester = @sem
            ORDER BY e.enrolled_on DESC";

        const string SqlLoadEnrolledSubjects = @"
            SELECT s.student_no, sub.subject_code
            FROM enrollment_subjects es
            JOIN enrollments e ON e.enrollment_id = es.enrollment_id
            JOIN students s ON s.student_id = e.student_id
            JOIN subjects sub ON sub.subject_id = es.subject_id
            WHERE e.school_year = @sy AND e.semester = @sem
            ORDER BY s.student_no, es.enrollment_subject_id";

        const string SqlLoadGrades = @"
            SELECT s.student_no, sub.subject_code, es.grade_type, es.grade
            FROM enrollment_subjects es
            JOIN enrollments e ON e.enrollment_id = es.enrollment_id
            JOIN students s ON s.student_id = e.student_id
            JOIN subjects sub ON sub.subject_id = es.subject_id
            WHERE e.school_year = @sy AND e.semester = @sem AND es.grade_type <> 'NONE'";

        const string SqlInsertStudent = @"
            INSERT INTO students (student_no, last_name, first_name, middle_name, birth_date, sex,
                                  address, contact_number, guardian_name, guardian_contact,
                                  civil_status, program_id, year_level, status)
            VALUES (@no, @last, @first, NULLIF(@middle, ''), CAST(@birth AS date), @sex,
                    @address, NULLIF(@contact, ''), @guardian, @gcontact,
                    @civil, (SELECT program_id FROM programs WHERE program_code = @program),
                    @year, @status)";

        const string SqlUpdateStudent = @"
            UPDATE students
               SET last_name = @last, first_name = @first, middle_name = NULLIF(@middle, ''),
                   birth_date = CAST(@birth AS date), sex = @sex, address = @address,
                   contact_number = NULLIF(@contact, ''), guardian_name = @guardian,
                   guardian_contact = @gcontact, civil_status = @civil,
                   program_id = (SELECT program_id FROM programs WHERE program_code = @program),
                   year_level = @year
             WHERE student_no = @no";

        const string SqlUpdateStudentStatus = "UPDATE students SET status = @status WHERE student_no = @no";

        const string SqlInsertProgram = @"
            INSERT INTO programs (program_code, program_name, is_active)
            VALUES (@code, @name, (@status = 'Active'))";

        const string SqlUpdateProgramStatus = "UPDATE programs SET is_active = (@status = 'Active') WHERE program_code = @code";

        const string SqlInsertSubject = @"
            INSERT INTO subjects (subject_code, subject_title, units, program_id, year_level, semester)
            VALUES (@code, @title, @units,
                    (SELECT program_id FROM programs WHERE program_code = @program), @year, @sem)";

        const string SqlUpsertEnrollment = @"
            INSERT INTO enrollments (student_id, program_id, school_year, semester, year_level)
            SELECT s.student_id, s.program_id, @sy, @sem, s.year_level
            FROM students s WHERE s.student_no = @no
            ON CONFLICT (student_id, school_year, semester) DO UPDATE SET enrolled_on = now()
            RETURNING enrollment_id";

        const string SqlRemoveOldEnrollmentSubjects = @"
            DELETE FROM enrollment_subjects
            WHERE enrollment_id = @enr
              AND subject_id NOT IN (SELECT subject_id FROM subjects WHERE subject_code = ANY(@codes))";

        const string SqlAddEnrollmentSubject = @"
            INSERT INTO enrollment_subjects (enrollment_id, subject_id)
            SELECT @enr, subject_id FROM subjects WHERE subject_code = @code
            ON CONFLICT (enrollment_id, subject_id) DO NOTHING";

        const string SqlSaveGrade = @"
            UPDATE enrollment_subjects
               SET grade_type = @type, grade = CAST(NULLIF(@grade, '') AS numeric)
             WHERE enrollment_id = (SELECT e.enrollment_id
                                    FROM enrollments e JOIN students s ON s.student_id = e.student_id
                                    WHERE s.student_no = @no AND e.school_year = @sy AND e.semester = @sem)
               AND subject_id = (SELECT subject_id FROM subjects WHERE subject_code = @code)";

        
        private string LevelText(int number)
        {
            if (number == 1) return "1st";
            if (number == 2) return "2nd";
            if (number == 3) return "3rd";
            return number + "th";
        }

        // "1st" or "1st Year" -> 1   (the database uses the number)
        private int LevelNumber(string text)
        {
            string digits = "";
            foreach (char c in NormalizeLevel(text))
            {
                if (char.IsDigit(c))
                {
                    digits = digits + c;
                }
            }

            int number;
            if (int.TryParse(digits, out number))
            {
                return number;
            }
            return 1;
        }

        // Reads column "i" of the current row as text ("" if it is empty in the database)
        private string Str(NpgsqlDataReader reader, int i)
        {
            if (reader.IsDBNull(i))
            {
                return "";
            }
            return Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture);
        }

        // Runs one INSERT / UPDATE / DELETE.
        // The values come as pairs:  "name", value, "name2", value2 ...
        private int Run(NpgsqlConnection conn, NpgsqlTransaction tx, string sql, params object[] pairs)
        {
            using (NpgsqlCommand cmd = new NpgsqlCommand(sql, conn, tx))
            {
                for (int i = 0; i < pairs.Length; i = i + 2)
                {
                    cmd.Parameters.AddWithValue((string)pairs[i], pairs[i + 1]);
                }
                return cmd.ExecuteNonQuery();
            }
        }

        // Shows a database problem in plain words
        private void ShowDbError(string what, Exception ex)
        {
            string message = ex.Message;
            if (message.Contains("23505") || message.ToLower().Contains("duplicate key"))
            {
                message = "That record already exists.\n\n" + message;
            }

            MessageBox.Show(what + "\n\n" + message, "Database error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        // =====================================================================
        //  READ EVERYTHING AT START-UP
        // =====================================================================

        // Fills students, programs, subjects, recentEnrollNos, enrolledSubjects and
        // grades from PostgreSQL. Returns false (after a message) if it can't.
        private bool LoadFromDatabase()
        {
            try
            {
                List<string[]> newPrograms = new List<string[]>();
                List<string[]> newSubjects = new List<string[]>();
                List<string[]> newStudents = new List<string[]>();
                List<string> newRecent = new List<string>();
                Dictionary<string, List<string>> newEnrolled = new Dictionary<string, List<string>>();
                Dictionary<string, string> newGrades = new Dictionary<string, string>();

                using (NpgsqlConnection conn = Db.Open())
                {
                    // ----- Programs: [0]=Code [1]=Name [2]=Status -----
                    using (NpgsqlCommand cmd = new NpgsqlCommand(SqlLoadPrograms, conn))
                    using (NpgsqlDataReader r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            newPrograms.Add(new string[] { Str(r, 0), Str(r, 1), Str(r, 2) });
                        }
                    }

                    // ----- Subjects: [0]=Code [1]=Title [2]=Units [3]=Year [4]=Sem [5]=Program -----
                    using (NpgsqlCommand cmd = new NpgsqlCommand(SqlLoadSubjects, conn))
                    using (NpgsqlDataReader r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            newSubjects.Add(new string[] { Str(r, 0), Str(r, 1), Str(r, 2),
                                LevelText(Convert.ToInt32(Str(r, 3))), LevelText(Convert.ToInt32(Str(r, 4))), Str(r, 5) });
                        }
                    }

                    // ----- Students: the 17 values described in PART 1 of Dashboard.cs -----
                    using (NpgsqlCommand cmd = new NpgsqlCommand(SqlLoadStudents, conn))
                    {
                        cmd.Parameters.AddWithValue("sy", DbSchoolYear);
                        cmd.Parameters.AddWithValue("sem", DbSemester);

                        using (NpgsqlDataReader r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                string last = Str(r, 1);
                                string first = Str(r, 2);
                                string middle = Str(r, 3);
                                bool isEnrolledThisTerm = (Str(r, 15) == "True");

                                newStudents.Add(new string[] {
                                    Str(r, 0), BuildFullName(last, first, middle), Str(r, 11),
                                    LevelText(Convert.ToInt32(Str(r, 12))), Str(r, 13), Str(r, 14),
                                    isEnrolledThisTerm ? "Confirmed" : "",
                                    last, first, middle,
                                    Str(r, 4), Str(r, 5), Str(r, 6), Str(r, 7),
                                    Str(r, 8), Str(r, 9), Str(r, 10) });
                            }
                        }
                    }

                    // ----- Newest enrollment first -----
                    using (NpgsqlCommand cmd = new NpgsqlCommand(SqlLoadRecentEnrollments, conn))
                    {
                        cmd.Parameters.AddWithValue("sy", DbSchoolYear);
                        cmd.Parameters.AddWithValue("sem", DbSemester);

                        using (NpgsqlDataReader r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                newRecent.Add(Str(r, 0));
                            }
                        }
                    }

                    // ----- Which subjects each student is enrolled in -----
                    using (NpgsqlCommand cmd = new NpgsqlCommand(SqlLoadEnrolledSubjects, conn))
                    {
                        cmd.Parameters.AddWithValue("sy", DbSchoolYear);
                        cmd.Parameters.AddWithValue("sem", DbSemester);

                        using (NpgsqlDataReader r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                string studentNo = Str(r, 0);
                                if (!newEnrolled.ContainsKey(studentNo))
                                {
                                    newEnrolled[studentNo] = new List<string>();
                                }
                                newEnrolled[studentNo].Add(Str(r, 1));
                            }
                        }
                    }

                    // ----- Grades: "1.75", "INC" or "Dropped" -----
                    using (NpgsqlCommand cmd = new NpgsqlCommand(SqlLoadGrades, conn))
                    {
                        cmd.Parameters.AddWithValue("sy", DbSchoolYear);
                        cmd.Parameters.AddWithValue("sem", DbSemester);

                        using (NpgsqlDataReader r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                string type = Str(r, 2);
                                string text = "";

                                if (type == "NUMERIC") text = Convert.ToDecimal(r.GetValue(3)).ToString("0.00", CultureInfo.InvariantCulture);
                                else if (type == "INC") text = "INC";
                                else if (type == "DROPPED") text = "Dropped";

                                if (text != "")
                                {
                                    newGrades[Str(r, 0) + "|" + Str(r, 1)] = text;
                                }
                            }
                        }
                    }
                }

                // Everything was read without a problem: now replace the old lists
                programs.Clear(); programs.AddRange(newPrograms);
                subjects.Clear(); subjects.AddRange(newSubjects);
                students.Clear(); students.AddRange(newStudents);
                recentEnrollNos.Clear(); recentEnrollNos.AddRange(newRecent);
                enrolledSubjects.Clear();
                foreach (KeyValuePair<string, List<string>> pair in newEnrolled)
                {
                    enrolledSubjects[pair.Key] = pair.Value;
                }
                grades.Clear();
                foreach (KeyValuePair<string, string> pair in newGrades)
                {
                    grades[pair.Key] = pair.Value;
                }

                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("The app could not read the database.\n\n" +
                                "Check that:\n" +
                                " 1. PostgreSQL is running\n" +
                                " 2. the password in Db.cs is correct\n" +
                                " 3. the database siars_db has the tables (Part 1, 2 and 4 scripts)\n\n" +
                                "Details: " + ex.Message,
                                "Database", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        // =====================================================================
        //  SAVE ONE CHANGE
        // =====================================================================

        // Students ----------------------------------------------------------

        // "s" is a student row (the 17 values from PART 1)
        private bool InsertStudentInDb(string[] s)
        {
            try
            {
                using (NpgsqlConnection conn = Db.Open())
                {
                    Run(conn, null, SqlInsertStudent,
                        "no", s[S_NO], "last", s[S_LAST], "first", s[S_FIRST], "middle", s[S_MIDDLE],
                        "birth", s[S_BIRTH], "sex", s[S_SEX], "address", s[S_ADDRESS],
                        "contact", s[S_CONTACT], "guardian", s[S_GUARDIAN], "gcontact", s[S_GUARDIANCONTACT],
                        "civil", s[S_CIVIL], "program", s[S_PROGRAM], "year", LevelNumber(s[S_YEAR]),
                        "status", s[S_STATUS]);
                }
                return true;
            }
            catch (Exception ex)
            {
                ShowDbError("The student could not be saved.", ex);
                return false;
            }
        }

        private bool UpdateStudentInDb(string[] s)
        {
            try
            {
                using (NpgsqlConnection conn = Db.Open())
                {
                    Run(conn, null, SqlUpdateStudent,
                        "no", s[S_NO], "last", s[S_LAST], "first", s[S_FIRST], "middle", s[S_MIDDLE],
                        "birth", s[S_BIRTH], "sex", s[S_SEX], "address", s[S_ADDRESS],
                        "contact", s[S_CONTACT], "guardian", s[S_GUARDIAN], "gcontact", s[S_GUARDIANCONTACT],
                        "civil", s[S_CIVIL], "program", s[S_PROGRAM], "year", LevelNumber(s[S_YEAR]));
                }
                return true;
            }
            catch (Exception ex)
            {
                ShowDbError("The changes could not be saved.", ex);
                return false;
            }
        }

        private bool UpdateStudentStatusInDb(string studentNo, string status)
        {
            try
            {
                using (NpgsqlConnection conn = Db.Open())
                {
                    Run(conn, null, SqlUpdateStudentStatus, "status", status, "no", studentNo);
                }
                return true;
            }
            catch (Exception ex)
            {
                ShowDbError("The status could not be changed.", ex);
                return false;
            }
        }

        // Programs and subjects --------------------------------------------

        private bool InsertProgramInDb(string code, string name, string status)
        {
            try
            {
                using (NpgsqlConnection conn = Db.Open())
                {
                    Run(conn, null, SqlInsertProgram, "code", code, "name", name, "status", status);
                }
                return true;
            }
            catch (Exception ex)
            {
                ShowDbError("The program could not be saved.", ex);
                return false;
            }
        }

        private bool UpdateProgramStatusInDb(string code, string status)
        {
            try
            {
                using (NpgsqlConnection conn = Db.Open())
                {
                    Run(conn, null, SqlUpdateProgramStatus, "status", status, "code", code);
                }
                return true;
            }
            catch (Exception ex)
            {
                ShowDbError("The program status could not be changed.", ex);
                return false;
            }
        }

        // programCode can be "ALL" (the subject is for every program)
        private bool InsertSubjectInDb(string code, string title, int units, string year, string sem, string programCode)
        {
            try
            {
                using (NpgsqlConnection conn = Db.Open())
                {
                    Run(conn, null, SqlInsertSubject, "code", code, "title", title, "units", units,
                        "program", programCode, "year", LevelNumber(year), "sem", LevelNumber(sem));
                }
                return true;
            }
            catch (Exception ex)
            {
                ShowDbError("The subject could not be saved.", ex);
                return false;
            }
        }

        // Enrollment --------------------------------------------------------

        // Saves the enrollment of one student for the current term.
        // Everything is saved together (a "transaction"): either all of it
        // is saved, or none of it. The student's status becomes "Enrolled".
        private bool SaveEnrollmentInDb(string studentNo, List<string> subjectCodes)
        {
            try
            {
                using (NpgsqlConnection conn = Db.Open())
                using (NpgsqlTransaction tx = conn.BeginTransaction())
                {
                    // 1. The enrollment record of this term (made once, reused if it exists)
                    int enrollmentId;
                    using (NpgsqlCommand cmd = new NpgsqlCommand(SqlUpsertEnrollment, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("sy", DbSchoolYear);
                        cmd.Parameters.AddWithValue("sem", DbSemester);
                        cmd.Parameters.AddWithValue("no", studentNo);
                        enrollmentId = Convert.ToInt32(cmd.ExecuteScalar());
                    }

                    // 2. Subjects that are no longer ticked are removed
                    //    (the grades of the other subjects are kept)
                    Run(conn, tx, SqlRemoveOldEnrollmentSubjects, "enr", enrollmentId, "codes", subjectCodes.ToArray());

                    // 3. Every ticked subject is added (if it is not there yet)
                    foreach (string code in subjectCodes)
                    {
                        Run(conn, tx, SqlAddEnrollmentSubject, "enr", enrollmentId, "code", code);
                    }

                    // 4. The student is now "Enrolled"
                    Run(conn, tx, SqlUpdateStudentStatus, "status", "Enrolled", "no", studentNo);

                    tx.Commit();
                }
                return true;
            }
            catch (Exception ex)
            {
                ShowDbError("The enrollment could not be saved.", ex);
                return false;
            }
        }

        // Grades ------------------------------------------------------------

        // gradeText is "1.75", "INC", "Dropped" or "" (no grade)
        private bool SaveGradeInDb(string studentNo, string subjectCode, string gradeText)
        {
            string type = "NONE";
            string number = "";

            if (gradeText == "INC") type = "INC";
            else if (gradeText == "Dropped") type = "DROPPED";
            else if (gradeText != "")
            {
                type = "NUMERIC";
                number = gradeText;
            }

            try
            {
                using (NpgsqlConnection conn = Db.Open())
                {
                    int rows = Run(conn, null, SqlSaveGrade, "type", type, "grade", number,
                                   "no", studentNo, "sy", DbSchoolYear, "sem", DbSemester, "code", subjectCode);

                    if (rows == 0)
                    {
                        MessageBox.Show("This student is not enrolled in that subject in the database.",
                                        "Database error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                ShowDbError("The grade could not be saved.", ex);
                return false;
            }
        }
    }
}