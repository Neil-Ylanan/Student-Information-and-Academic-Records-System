using Npgsql;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Student_Information_and_AcademicRecords_System
{
    public partial class StudentDashboard : Form
    {
        // The term shown first (same as the Registrar's screens)
        private const string CurrentSchoolYear = "2026-2027";
        private const int CurrentSemester = 1;

        // Text in front of the total units number. Use "" to show only the number.
        private const string TotalUnitsCaption = "";

        private bool loadingTerms = false;

        // My Records: the rows shown in the table (also used by Preview and Export)
        private readonly List<string[]> recordRows = new List<string[]>();
        private string recordGwa = "N/A";
        private string recordUnitsEarned = "0";
        private int printIndex = 0;

        public StudentDashboard()
        {
            InitializeComponent();
            this.Load -= StudentDashboard_Load;     // -= first: connected exactly once
            this.Load += StudentDashboard_Load;
        }

        // Runs when the form opens
        private void StudentDashboard_Load(object sender, EventArgs e)
        {
            // Only a Student may open this screen
            if (Session.Role != "Student")
            {
                MessageBox.Show("You are not allowed to open this screen.", "Access denied");
                this.BeginInvoke(new MethodInvoker(this.Close));
                return;
            }

            LockProfileFields();
            LoadMyProfile();
            InitTermBoxes();
            ShowPage(ProfilePanel);
        }

        // Shows one panel and hides the others
        private void ShowPage(Control page)
        {
            ProfilePanel.Visible = (page == ProfilePanel);
            SubjectsPanel.Visible = (page == SubjectsPanel);
            RecordsPanel.Visible = (page == RecordsPanel);
            page.BringToFront();
        }

        // ================= MY PROFILE =================

        // The student can only LOOK at the profile, not change it
        private void LockProfileFields()
        {
            LastnameTB.ReadOnly = true;
            FirstnameTB.ReadOnly = true;
            middlenametb.ReadOnly = true;
            txtBirthdate.ReadOnly = true;
            ContactTB.ReadOnly = true;
            AddressTB.ReadOnly = true;
            GuardiannameTB.ReadOnly = true;
            GuardianContactTB.ReadOnly = true;
            SexCB.Enabled = false;
        }

        private static string YearText(string level)
        {
            switch (level)
            {
                case "1": return "1st Year";
                case "2": return "2nd Year";
                case "3": return "3rd Year";
                default: return level + "th Year";
            }
        }

        // Reads the logged-in student's own record (found through the username)
        private void LoadMyProfile()
        {
            string[] p = null;

            try
            {
                using (var conn = Db.Open())
                using (var cmd = new NpgsqlCommand(
                    @"SELECT s.student_no, s.last_name, s.first_name, COALESCE(s.middle_name, ''),
                             to_char(s.birth_date, 'YYYY-MM-DD'), s.sex, s.civil_status,
                             COALESCE(s.contact_number, ''), s.address, s.guardian_name,
                             s.guardian_contact, p.program_name, s.year_level, s.status
                      FROM users u
                      JOIN students s ON s.student_id = u.student_id
                      JOIN programs p ON p.program_id = s.program_id
                      WHERE u.username = @u AND u.role = 'Student' AND u.is_active", conn))
                {
                    cmd.Parameters.AddWithValue("u", Session.Username);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            p = new string[14];
                            for (int i = 0; i < 14; i++) p[i] = Convert.ToString(r.GetValue(i));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load your profile:\n" + ex.Message, "My Profile");
                return;
            }

            if (p == null)
            {
                MessageBox.Show("Your student record could not be found. Please contact the Registrar.",
                    "My Profile");
                this.BeginInvoke(new MethodInvoker(this.Close));
                return;
            }

            // Top of the screen
            string middleInitial = p[3] != "" ? " " + p[3].Substring(0, 1) + "." : "";
            studentNamelbl.Text = p[1] + ", " + p[2] + middleInitial;
            studentIdlbl.Text = p[0];
            programlbl.Text = p[11];
            yearLevellbl.Text = YearText(p[12]);
            statuslbl.Text = p[13];

            // The profile boxes
            LastnameTB.Text = p[1];
            FirstnameTB.Text = p[2];
            middlenametb.Text = p[3];
            txtBirthdate.Text = p[4];
            if (SexCB.Items.Count == 0) SexCB.Items.AddRange(new object[] { "Female", "Male" });
            SexCB.SelectedItem = p[5];
            ContactTB.Text = p[7];
            AddressTB.Text = p[8];
            GuardiannameTB.Text = p[9];
            GuardianContactTB.Text = p[10];
        }

        // ================= MY SUBJECTS =================

        // Fills the school year and semester drop-downs (same as the Registrar's screens)
        private void InitTermBoxes()
        {
            loadingTerms = true;

            // School years: the one before, the current one, the next one
            cmbSchoolYear.Items.Clear();
            int y;
            if (!int.TryParse(CurrentSchoolYear.Substring(0, 4), out y)) y = DateTime.Now.Year;
            for (int k = -1; k <= 1; k++)
                cmbSchoolYear.Items.Add((y + k) + "-" + (y + k + 1));
            cmbSchoolYear.SelectedItem = CurrentSchoolYear;

            cmbSemester.Items.Clear();
            cmbSemester.Items.Add("1st Semester");
            cmbSemester.Items.Add("2nd Semester");
            cmbSemester.Items.Add("Midterm / Summer");
            cmbSemester.SelectedIndex = CurrentSemester - 1;

            loadingTerms = false;
        }

        private string SelectedSchoolYear()
        {
            return cmbSchoolYear.Text != "" ? cmbSchoolYear.Text : CurrentSchoolYear;
        }

        private int SelectedSemesterNumber()
        {
            return cmbSemester.SelectedIndex < 0 ? CurrentSemester : cmbSemester.SelectedIndex + 1;
        }

        // Sets up the columns of the subjects table
        private void SetupSubjectsGrid()
        {
            DataGridView g = dgvStudentSubjectLists;
            g.Columns.Clear();
            g.Columns.Add("colCode", "Code");
            g.Columns.Add("colTitle", "Title");
            g.Columns.Add("colUnits", "Units");
            g.Columns.Add("colInstructor", "Instructor");

            g.ReadOnly = true;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.RowHeadersVisible = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            g.Columns["colCode"].FillWeight = 15;
            g.Columns["colTitle"].FillWeight = 50;
            g.Columns["colUnits"].FillWeight = 10;
            g.Columns["colInstructor"].FillWeight = 25;
            g.Columns["colUnits"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }

        // Reads the subjects of the chosen term. Only the student's own enrollment is read.
        private void LoadMySubjects()
        {
            SetupSubjectsGrid();
            int totalUnits = 0;

            try
            {
                using (var conn = Db.Open())
                using (var cmd = new NpgsqlCommand(
                    @"SELECT sub.subject_code, sub.subject_title, sub.units,
                             COALESCE(i.last_name || ', ' || i.first_name, 'TBA')
                      FROM users u
                      JOIN enrollments e ON e.student_id = u.student_id
                      JOIN enrollment_subjects es ON es.enrollment_id = e.enrollment_id
                      JOIN subjects sub ON sub.subject_id = es.subject_id
                      LEFT JOIN subject_assignments a ON a.subject_id = sub.subject_id
                             AND a.school_year = e.school_year AND a.semester = e.semester
                      LEFT JOIN instructors i ON i.instructor_id = a.instructor_id
                      WHERE u.username = @u AND u.role = 'Student' AND u.is_active
                        AND e.school_year = @sy AND e.semester = @sem
                      ORDER BY sub.subject_code", conn))
                {
                    cmd.Parameters.AddWithValue("u", Session.Username);
                    cmd.Parameters.AddWithValue("sy", SelectedSchoolYear());
                    cmd.Parameters.AddWithValue("sem", SelectedSemesterNumber());
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            int units = r.GetInt16(2);
                            totalUnits += units;
                            dgvStudentSubjectLists.Rows.Add(r.GetString(0), r.GetString(1), units, r.GetString(3));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load your subjects:\n" + ex.Message, "My Subjects");
            }

            totalUnitslbl.Text = TotalUnitsCaption + totalUnits;
            dgvStudentSubjectLists.ClearSelection();
        }

        // School year or semester changed
        private void cmbSchoolYear_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loadingTerms) return;
            LoadMySubjects();
        }

        private void cmbSemester_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loadingTerms) return;
            LoadMySubjects();
        }

        // ================= MY RECORDS =================

        private static string SemesterText(int sem)
        {
            if (sem == 1) return "1st Semester";
            if (sem == 2) return "2nd Semester";
            return "Midterm / Summer";
        }

        // Reads all graded subjects of the logged-in student, plus GWA and units earned.
        // Only this student's own rows are read (found through the username).
        private void LoadMyRecords()
        {
            // Header (already read by LoadMyProfile)
            lblStudentName.Text = studentNamelbl.Text;
            lblStudentId.Text = studentIdlbl.Text;
            lblStudentProgram.Text = programlbl.Text;
            lblStudentYearLevel.Text = yearLevellbl.Text;

            recordRows.Clear();
            recordGwa = "N/A";
            recordUnitsEarned = "0";

            try
            {
                using (var conn = Db.Open())
                {
                    // The graded subjects, oldest term first
                    using (var cmd = new NpgsqlCommand(
                        @"SELECT v.subject_code, v.subject_title, v.units, v.school_year, v.semester,
                                 v.grade_type, v.grade, COALESCE(v.remark, '')
                          FROM users u
                          JOIN v_academic_record v ON v.student_id = u.student_id
                          WHERE u.username = @u AND u.role = 'Student' AND u.is_active
                            AND v.grade_type <> 'NONE'
                          ORDER BY v.school_year, v.semester, v.subject_code", conn))
                    {
                        cmd.Parameters.AddWithValue("u", Session.Username);
                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                string type = r.GetString(5);
                                string grade;
                                if (type == "NUMERIC") grade = Convert.ToDecimal(r.GetValue(6)).ToString("0.00");
                                else if (type == "INC") grade = "INC";
                                else grade = "Dropped";

                                recordRows.Add(new string[]
                                {
                                    r.GetString(0),                          // code
                                    r.GetString(1),                          // title
                                    r.GetInt16(2).ToString(),                // units
                                    r.GetString(3),                          // school year
                                    SemesterText(r.GetInt16(4)),             // semester
                                    grade,                                   // grade
                                    r.GetString(7)                           // remark
                                });
                            }
                        }
                    }

                    // GWA and units earned
                    using (var cmd = new NpgsqlCommand(
                        @"SELECT g.gwa, g.units_earned
                          FROM users u
                          JOIN v_student_gwa g ON g.student_id = u.student_id
                          WHERE u.username = @u AND u.role = 'Student' AND u.is_active", conn))
                    {
                        cmd.Parameters.AddWithValue("u", Session.Username);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (r.Read())
                            {
                                if (!r.IsDBNull(0)) recordGwa = Convert.ToDecimal(r.GetValue(0)).ToString("0.00");
                                recordUnitsEarned = Convert.ToString(r.GetValue(1));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load your records:\n" + ex.Message, "My Records");
            }

            // Show them
            DataGridView g = guna2DataGridView1;
            g.Rows.Clear();
            g.AllowUserToAddRows = false;
            g.RowHeadersVisible = false;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.Columns["colReportSubjectCode"].FillWeight = 14;
            g.Columns["colReportSubjectTitle"].FillWeight = 32;
            g.Columns["colReportUnits"].FillWeight = 8;
            g.Columns["colReportSchoolYear"].FillWeight = 14;
            g.Columns["colReportSemester"].FillWeight = 14;
            g.Columns["colReportGrade"].FillWeight = 8;
            g.Columns["colReportRemark"].FillWeight = 10;
            g.Columns["colReportUnits"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            g.Columns["colReportGrade"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            foreach (string[] row in recordRows)
                g.Rows.Add(row[0], row[1], row[2], row[3], row[4], row[5], row[6]);
            g.ClearSelection();

            lblGWA.Text = recordGwa;
            lblUnitsEarned.Text = recordUnitsEarned;
        }

        // Preview button: shows a print preview of the academic record
        private void btnPreview_Click(object sender, EventArgs e)
        {
            LoadMyRecords();   // always show the latest grades

            if (recordRows.Count == 0)
            {
                MessageBox.Show("You have no graded subjects yet.", "My Records");
                return;
            }

            using (var doc = new PrintDocument())
            {
                doc.DocumentName = "Academic Record";
                doc.BeginPrint += (s, a) => printIndex = 0;
                doc.PrintPage += PrintRecordPage;

                using (var dlg = new PrintPreviewDialog())
                {
                    dlg.Document = doc;
                    dlg.Width = 950;
                    dlg.Height = 750;
                    dlg.ShowDialog(this);
                }
            }
        }

        // Draws one page of the academic record (the header repeats on every page)
        private void PrintRecordPage(object sender, PrintPageEventArgs e)
        {
            Rectangle m = e.MarginBounds;
            float[] width = { 85, 255, 40, 80, 120, 50, 65 };
            float total = 0;
            foreach (float w in width) total += w;
            float k = m.Width / total;

            string[] heads = { "Code", "Title", "Units", "School Year", "Semester", "Grade", "Remark" };

            using (Font titleFont = new Font("Segoe UI", 14, FontStyle.Bold))
            using (Font boldFont = new Font("Segoe UI", 9, FontStyle.Bold))
            using (Font normalFont = new Font("Segoe UI", 9))
            using (StringFormat sf = new StringFormat())
            {
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;

                float y = m.Top;
                e.Graphics.DrawString("VSU Isabel Campus - Academic Record", titleFont, Brushes.Black, m.Left, y);
                y += 34;
                e.Graphics.DrawString("Name: " + lblStudentName.Text + "     ID: " + lblStudentId.Text,
                    normalFont, Brushes.Black, m.Left, y);
                y += 18;
                e.Graphics.DrawString("Program: " + lblStudentProgram.Text + "     " + lblStudentYearLevel.Text,
                    normalFont, Brushes.Black, m.Left, y);
                y += 28;

                // Column headings
                float x = m.Left;
                for (int c = 0; c < heads.Length; c++)
                {
                    e.Graphics.DrawString(heads[c], boldFont, Brushes.Black,
                        new RectangleF(x, y, width[c] * k, 18), sf);
                    x += width[c] * k;
                }
                y += 20;
                e.Graphics.DrawLine(Pens.Black, m.Left, y, m.Right, y);
                y += 4;

                // Rows
                while (printIndex < recordRows.Count)
                {
                    if (y + 20 > m.Bottom - 40)
                    {
                        e.HasMorePages = true;   // continue on the next page
                        return;
                    }

                    string[] row = recordRows[printIndex];
                    x = m.Left;
                    for (int c = 0; c < row.Length; c++)
                    {
                        e.Graphics.DrawString(row[c], normalFont, Brushes.Black,
                            new RectangleF(x, y, width[c] * k - 4, 18), sf);
                        x += width[c] * k;
                    }
                    y += 20;
                    printIndex++;
                }

                // End of the table: GWA and units earned
                y += 8;
                e.Graphics.DrawLine(Pens.Black, m.Left, y, m.Right, y);
                y += 6;
                e.Graphics.DrawString("General Weighted Average: " + recordGwa + "     Units Earned: " + recordUnitsEarned,
                    boldFont, Brushes.Black, m.Left, y);
                e.HasMorePages = false;
            }
        }

        // Export button: saves the records as a CSV file (opens in Excel)
        private void btnExport_Click(object sender, EventArgs e)
        {
            LoadMyRecords();   // always export the latest grades

            if (recordRows.Count == 0)
            {
                MessageBox.Show("You have no graded subjects to export yet.", "My Records");
                return;
            }

            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = "Export my records";
                dlg.Filter = "CSV file (*.csv)|*.csv";
                dlg.FileName = "Academic_Record_" + lblStudentId.Text;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine(Csv("Name") + "," + Csv(lblStudentName.Text));
                    sb.AppendLine(Csv("Student ID") + "," + Csv(lblStudentId.Text));
                    sb.AppendLine(Csv("Program") + "," + Csv(lblStudentProgram.Text));
                    sb.AppendLine(Csv("Year Level") + "," + Csv(lblStudentYearLevel.Text));
                    sb.AppendLine(Csv("GWA") + "," + Csv(recordGwa));
                    sb.AppendLine(Csv("Units Earned") + "," + Csv(recordUnitsEarned));
                    sb.AppendLine();
                    sb.AppendLine("Subject Code,Title,Units,School Year,Semester,Grade,Remark");
                    foreach (string[] row in recordRows)
                    {
                        string[] cells = new string[row.Length];
                        for (int i = 0; i < row.Length; i++) cells[i] = Csv(row[i]);
                        sb.AppendLine(string.Join(",", cells));
                    }

                    File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
                    MessageBox.Show("Your records were saved.", "My Records");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Could not save the file:\n" + ex.Message, "My Records");
                }
            }
        }

        // Puts a value in quotes so commas and quotes inside it do not break the CSV
        private static string Csv(string value)
        {
            return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
        }

        // ================= MENU BUTTONS =================
        private void btnMyProfile_Click(object sender, EventArgs e)
        {
            LoadMyProfile();
            ShowPage(ProfilePanel);
        }

        private void btnMySubjects_Click(object sender, EventArgs e)
        {
            LoadMySubjects();
            ShowPage(SubjectsPanel);
        }

        private void btnMyRecords_Click(object sender, EventArgs e)
        {
            LoadMyRecords();
            ShowPage(RecordsPanel);
        }

        // ================= LOGOUT =================
        private void StudentLogout()
        {
            if (MessageBox.Show("Log out of SIARS?", "Logout",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                this.DialogResult = DialogResult.Retry;   // the login screen shows again
                this.Close();
            }
        }

        private void btnLogout_Click(object sender, EventArgs e)
        {
            StudentLogout();
        }

        // ---------- empty handlers (the Designer needs these names) ----------
        private void label2_Click(object sender, EventArgs e) { }
        private void studentNamelbl_Click(object sender, EventArgs e) { }
        private void studentIdlbl_Click(object sender, EventArgs e) { }
        private void programlbl_Click(object sender, EventArgs e) { }
        private void yearLevellbl_Click(object sender, EventArgs e) { }
        private void statuslbl_Click(object sender, EventArgs e) { }
        private void LastnameTB_TextChanged(object sender, EventArgs e) { }
        private void FirstnameTB_TextChanged(object sender, EventArgs e) { }
        private void middlenametb_TextChanged(object sender, EventArgs e) { }
        private void txtBirthdate_TextChanged(object sender, EventArgs e) { }
        private void SexCB_SelectedIndexChanged(object sender, EventArgs e) { }
        private void ContactTB_TextChanged(object sender, EventArgs e) { }
        private void AddressTB_TextChanged(object sender, EventArgs e) { }
        private void GuardiannameTB_TextChanged(object sender, EventArgs e) { }
        private void GuardianContactTB_TextChanged(object sender, EventArgs e) { }
        private void guna2HtmlLabel48_Click(object sender, EventArgs e) { }
        private void totalUnitslbl_Click(object sender, EventArgs e) { }
        private void dgvStudentSubjectLists_CellContentClick(object sender, DataGridViewCellEventArgs e) { }
        private void lblStudentName_Click(object sender, EventArgs e) { }
        private void lblStudentId_Click(object sender, EventArgs e) { }
        private void lblStudentYearLevel_Click(object sender, EventArgs e) { }
        private void lblStudentProgram_Click(object sender, EventArgs e) { }
        private void guna2DataGridView1_CellContentClick(object sender, DataGridViewCellEventArgs e) { }
        private void lblGWA_Click(object sender, EventArgs e) { }
        private void lblUnitsEarned_Click(object sender, EventArgs e) { }
    }
}