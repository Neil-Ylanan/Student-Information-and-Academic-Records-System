using Npgsql;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Student_Information_and_AcademicRecords_System
{
    public partial class InstructorDashboard : Form
    {
        // The term shown first (same as the Registrar's and Student screens)
        private const string CurrentSchoolYear = "2026-2027";
        private const int CurrentSemester = 1;

        // The logged-in instructor (found through the username)
        private string myName = "";

        // True while the code fills drop-downs, so their events do nothing
        private bool loading = false;

        // One row of a class sheet (students of one subject)
        private class SheetRow
        {
            public int Id;
            public string StudentNo;
            public string Name;
            public string Program;
            public int YearLevel;
            public string GradeType;
            public string Grade;
            public string Remark;
        }

        // Grades page: the grade text each row had when it was loaded (to find what changed)
        private readonly Dictionary<int, string> loadedGrades = new Dictionary<int, string>();

        // Class Lists page: the rows shown (also used by Preview and Export)
        private readonly List<SheetRow> classRows = new List<SheetRow>();
        private string classSubjectText = "";
        private string classTermText = "";
        private int printIndex = 0;

        // Grades page: the filter values last loaded (to go back if the instructor says No)
        private string lastGradesYear = "";
        private int lastGradesSem = 0;
        private string lastGradesCode = "";

        // True once the instructor confirmed Log Out (so the closing check does not ask again)
        private bool closingConfirmed = false;

        public InstructorDashboard()
        {
            InitializeComponent();
            this.Load -= InstructorDashboard_Load;     // -= first: connected exactly once
            this.Load += InstructorDashboard_Load;
            dgvMySubjects.CellClick -= dgvMySubjects_CellClick;
            dgvMySubjects.CellClick += dgvMySubjects_CellClick;
            dgvGrades.CellEndEdit -= dgvGrades_CellEndEdit;
            dgvGrades.CellEndEdit += dgvGrades_CellEndEdit;
            this.FormClosing -= InstructorDashboard_FormClosing;
            this.FormClosing += InstructorDashboard_FormClosing;
        }

        // Runs when the form opens
        private void InstructorDashboard_Load(object sender, EventArgs e)
        {
            // Only an Instructor may open this screen
            if (Session.Role != "Instructor")
            {
                MessageBox.Show("You are not allowed to open this screen.", "Access denied");
                this.BeginInvoke(new MethodInvoker(this.Close));
                return;
            }

            if (!LoadMyName())
            {
                MessageBox.Show("Your instructor record could not be found. Please contact the Registrar.",
                    "Instructor");
                this.BeginInvoke(new MethodInvoker(this.Close));
                return;
            }

            SetProfileHeaders();
            SetupGrids();
            InitFilters();
            LoadDashboard();
            ShowPage(DashboardPanel);
        }

        // Shows one panel and hides the others
        private void ShowPage(Control page)
        {
            DashboardPanel.Visible = (page == DashboardPanel);
            GradesPanel.Visible = (page == GradesPanel);
            ClassListsPanel.Visible = (page == ClassListsPanel);
            page.BringToFront();
        }

        // ================= SMALL HELPERS =================

        private static string SemesterText(int sem)
        {
            if (sem == 1) return "1st Semester";
            if (sem == 2) return "2nd Semester";
            return "Midterm / Summer";
        }

        private static string YearText(int level)
        {
            switch (level)
            {
                case 1: return "1st Year";
                case 2: return "2nd Year";
                case 3: return "3rd Year";
                default: return level + "th Year";
            }
        }

        // Reads the instructor's name from the database
        private bool LoadMyName()
        {
            try
            {
                using (var conn = Db.Open())
                using (var cmd = new NpgsqlCommand(
                    @"SELECT i.last_name || ', ' || i.first_name
                      FROM users u
                      JOIN instructors i ON i.instructor_id = u.instructor_id
                      WHERE u.username = @u AND u.role = 'Instructor' AND u.is_active AND i.is_active", conn))
                {
                    cmd.Parameters.AddWithValue("u", Session.Username);
                    object o = cmd.ExecuteScalar();
                    if (o == null) return false;
                    myName = Convert.ToString(o);
                    return true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load your account:\n" + ex.Message, "Instructor");
                return false;
            }
        }

        // The instructor's name and first letter at the top of each page
        private void SetProfileHeaders()
        {
            guna2HtmlLabel4.Text = myName;
            guna2HtmlLabel6.Text = myName;
            guna2HtmlLabel14.Text = myName;
            string letter = myName.Length > 0 ? myName.Substring(0, 1) : "I";
            guna2CircleButton1.Text = letter;
            guna2CircleButton2.Text = letter;
            guna2CircleButton3.Text = letter;
        }

        // Basic settings of the three tables
        private void SetupGrids()
        {
            // Dashboard table: look only (clicking Actions opens the grades)
            dgvMySubjects.ReadOnly = true;
            dgvMySubjects.AllowUserToAddRows = false;
            dgvMySubjects.AllowUserToDeleteRows = false;
            dgvMySubjects.RowHeadersVisible = false;
            dgvMySubjects.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvMySubjects.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvMySubjects.Columns["subjectCodeCol"].FillWeight = 15;
            dgvMySubjects.Columns["subjectTitleCol"].FillWeight = 40;
            dgvMySubjects.Columns["studentsNumCol"].FillWeight = 10;
            dgvMySubjects.Columns["gradeStatusCol"].FillWeight = 17;
            dgvMySubjects.Columns["actionsCol"].FillWeight = 18;
            dgvMySubjects.Columns["studentsNumCol"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            // Grades table: only the Grade column can be typed in
            dgvGrades.ReadOnly = false;
            dgvGrades.AllowUserToAddRows = false;
            dgvGrades.AllowUserToDeleteRows = false;
            dgvGrades.RowHeadersVisible = false;
            dgvGrades.EditMode = DataGridViewEditMode.EditOnEnter;
            dgvGrades.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvGrades.Columns["colStudentIdGrade"].ReadOnly = true;
            dgvGrades.Columns["colStudentNameGrade"].ReadOnly = true;
            dgvGrades.Columns["colInputGrades"].ReadOnly = false;
            dgvGrades.Columns["colRemarks"].ReadOnly = true;
            dgvGrades.Columns["colStudentIdGrade"].FillWeight = 20;
            dgvGrades.Columns["colStudentNameGrade"].FillWeight = 40;
            dgvGrades.Columns["colInputGrades"].FillWeight = 20;
            dgvGrades.Columns["colRemarks"].FillWeight = 20;
            dgvGrades.Columns["colInputGrades"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            lblInvalidInputWarning.Visible = false;

            // Class list table: look only
            guna2DataGridView1.ReadOnly = true;
            guna2DataGridView1.AllowUserToAddRows = false;
            guna2DataGridView1.AllowUserToDeleteRows = false;
            guna2DataGridView1.RowHeadersVisible = false;
            guna2DataGridView1.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            guna2DataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            guna2DataGridView1.Columns["colStudentNo"].FillWeight = 8;
            guna2DataGridView1.Columns["colStudentIdInClassLists"].FillWeight = 20;
            guna2DataGridView1.Columns["colStudentNameInClassLists"].FillWeight = 37;
            guna2DataGridView1.Columns["colProgramInClassLists"].FillWeight = 17;
            guna2DataGridView1.Columns["colYearLevelInClassLists"].FillWeight = 18;
        }

        // ================= FILTERS (school year, semester, subject) =================

        private void FillTermBoxes(ComboBox year, ComboBox sem)
        {
            year.DropDownStyle = ComboBoxStyle.DropDownList;
            sem.DropDownStyle = ComboBoxStyle.DropDownList;

            // School years: the one before, the current one, the next one
            year.Items.Clear();
            int y;
            if (!int.TryParse(CurrentSchoolYear.Substring(0, 4), out y)) y = DateTime.Now.Year;
            for (int k = -1; k <= 1; k++)
                year.Items.Add((y + k) + "-" + (y + k + 1));
            year.SelectedItem = CurrentSchoolYear;

            sem.Items.Clear();
            sem.Items.Add("1st Semester");
            sem.Items.Add("2nd Semester");
            sem.Items.Add("Midterm / Summer");
            sem.SelectedIndex = CurrentSemester - 1;
        }

        // Subject drop-down: only the subjects assigned to THIS instructor in that term
        private void FillSubjects(ComboBox cmb, string sy, int sem)
        {
            cmb.DropDownStyle = ComboBoxStyle.DropDownList;
            cmb.Items.Clear();

            try
            {
                using (var conn = Db.Open())
                using (var cmd = new NpgsqlCommand(
                    @"SELECT sub.subject_code || ' - ' || sub.subject_title
                      FROM subject_assignments a
                      JOIN users u ON u.instructor_id = a.instructor_id
                      JOIN subjects sub ON sub.subject_id = a.subject_id
                      WHERE u.username = @u AND u.role = 'Instructor' AND u.is_active
                        AND a.school_year = @sy AND a.semester = @sem
                      ORDER BY sub.subject_code", conn))
                {
                    cmd.Parameters.AddWithValue("u", Session.Username);
                    cmd.Parameters.AddWithValue("sy", sy);
                    cmd.Parameters.AddWithValue("sem", sem);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read()) cmb.Items.Add(r.GetString(0));
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load your subjects:\n" + ex.Message, "Subjects");
            }

            if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
        }

        private void InitFilters()
        {
            loading = true;
            FillTermBoxes(cmbSchoolYearFilterForGrades, cmbSemesterFilterForGrades);
            FillTermBoxes(cmbSchoolYearFilterForClassLists, cmbSemesterFilterForClassLists);
            FillSubjects(cmbSubjectsFilterForGrades, GradesSchoolYear(), GradesSemester());
            FillSubjects(cmbSubjectsFilerForClassLists, ClassSchoolYear(), ClassSemester());
            loading = false;
        }

        private string GradesSchoolYear()
        {
            return cmbSchoolYearFilterForGrades.Text != "" ? cmbSchoolYearFilterForGrades.Text : CurrentSchoolYear;
        }

        private int GradesSemester()
        {
            return cmbSemesterFilterForGrades.SelectedIndex < 0 ? CurrentSemester : cmbSemesterFilterForGrades.SelectedIndex + 1;
        }

        private string ClassSchoolYear()
        {
            return cmbSchoolYearFilterForClassLists.Text != "" ? cmbSchoolYearFilterForClassLists.Text : CurrentSchoolYear;
        }

        private int ClassSemester()
        {
            return cmbSemesterFilterForClassLists.SelectedIndex < 0 ? CurrentSemester : cmbSemesterFilterForClassLists.SelectedIndex + 1;
        }

        // "CSIT 106 - Application Development" -> "CSIT 106"
        private static string SubjectCode(ComboBox cmb)
        {
            if (cmb.Text == "") return "";
            return cmb.Text.Split(new string[] { " - " }, StringSplitOptions.None)[0].Trim();
        }

        // Selects the subject with this code in the drop-down
        private static void SelectSubject(ComboBox cmb, string code)
        {
            for (int i = 0; i < cmb.Items.Count; i++)
            {
                if (cmb.Items[i].ToString().StartsWith(code + " - "))
                {
                    cmb.SelectedIndex = i;
                    return;
                }
            }
        }

        // ================= READING A CLASS SHEET =================

        // The students of ONE subject, only if the subject belongs to the logged-in instructor
        private List<SheetRow> ReadSheet(string code, string sy, int sem)
        {
            List<SheetRow> list = new List<SheetRow>();
            if (code == "") return list;

            using (var conn = Db.Open())
            using (var cmd = new NpgsqlCommand(
                @"SELECT es.enrollment_subject_id, st.student_no, st.last_name || ', ' || st.first_name,
                         p.program_code, st.year_level, es.grade_type, es.grade, COALESCE(es.remark, '')
                  FROM enrollment_subjects es
                  JOIN enrollments e ON e.enrollment_id = es.enrollment_id
                  JOIN students st ON st.student_id = e.student_id
                  JOIN programs p ON p.program_id = st.program_id
                  JOIN subjects sub ON sub.subject_id = es.subject_id
                  WHERE sub.subject_code = @code AND e.school_year = @sy AND e.semester = @sem
                    AND st.status <> 'Drop'
                    AND EXISTS (SELECT 1 FROM subject_assignments a
                                  JOIN users u ON u.instructor_id = a.instructor_id
                                 WHERE u.username = @u AND u.role = 'Instructor' AND u.is_active
                                   AND a.subject_id = sub.subject_id
                                   AND a.school_year = e.school_year AND a.semester = e.semester)
                  ORDER BY st.last_name, st.first_name", conn))
            {
                cmd.Parameters.AddWithValue("code", code);
                cmd.Parameters.AddWithValue("sy", sy);
                cmd.Parameters.AddWithValue("sem", sem);
                cmd.Parameters.AddWithValue("u", Session.Username);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        SheetRow s = new SheetRow();
                        s.Id = r.GetInt32(0);
                        s.StudentNo = r.GetString(1);
                        s.Name = r.GetString(2);
                        s.Program = r.GetString(3);
                        s.YearLevel = r.GetInt16(4);
                        s.GradeType = r.GetString(5);
                        s.Grade = r.IsDBNull(6) ? "" : Convert.ToDecimal(r.GetValue(6)).ToString("0.00", CultureInfo.InvariantCulture);
                        s.Remark = r.GetString(7);
                        list.Add(s);
                    }
                }
            }
            return list;
        }

        // What the instructor sees in the Grade column
        private static string GradeText(SheetRow s)
        {
            if (s.GradeType == "NUMERIC") return s.Grade;
            if (s.GradeType == "INC") return "INC";
            if (s.GradeType == "DROPPED") return "DRP";
            return "";
        }

        // ================= DASHBOARD =================

        private void LoadDashboard()
        {
            lblSemesterAndSchoolYear.Text = SemesterText(CurrentSemester) + ", " + CurrentSchoolYear;
            dgvMySubjects.Rows.Clear();

            int subjects = 0;
            long pendingTotal = 0;
            long studentsHandled = 0;

            try
            {
                using (var conn = Db.Open())
                {
                    // My subjects of this term, with student count and grades still pending
                    // (pending = no grade yet, or INC)
                    using (var cmd = new NpgsqlCommand(
                        @"SELECT sub.subject_code, sub.subject_title,
                                 (SELECT COUNT(*) FROM enrollment_subjects es
                                    JOIN enrollments e ON e.enrollment_id = es.enrollment_id
                                    JOIN students st ON st.student_id = e.student_id
                                   WHERE es.subject_id = sub.subject_id AND e.school_year = a.school_year
                                     AND e.semester = a.semester AND st.status <> 'Drop') AS students,
                                 (SELECT COUNT(*) FROM enrollment_subjects es
                                    JOIN enrollments e ON e.enrollment_id = es.enrollment_id
                                    JOIN students st ON st.student_id = e.student_id
                                   WHERE es.subject_id = sub.subject_id AND e.school_year = a.school_year
                                     AND e.semester = a.semester AND st.status <> 'Drop'
                                     AND es.grade_type IN ('NONE', 'INC')) AS pending
                          FROM subject_assignments a
                          JOIN users u ON u.instructor_id = a.instructor_id
                          JOIN subjects sub ON sub.subject_id = a.subject_id
                          WHERE u.username = @u AND u.role = 'Instructor' AND u.is_active
                            AND a.school_year = @sy AND a.semester = @sem
                          ORDER BY sub.subject_code", conn))
                    {
                        cmd.Parameters.AddWithValue("u", Session.Username);
                        cmd.Parameters.AddWithValue("sy", CurrentSchoolYear);
                        cmd.Parameters.AddWithValue("sem", CurrentSemester);
                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                long students = r.GetInt64(2);
                                long pending = r.GetInt64(3);
                                subjects++;
                                pendingTotal += pending;

                                string status;
                                if (students == 0) status = "No students";
                                else if (pending == 0) status = "Complete";
                                else status = pending + " pending";

                                int row = dgvMySubjects.Rows.Add(r.GetString(0), r.GetString(1), students, status, "Encode grades");
                                dgvMySubjects.Rows[row].Tag = r.GetString(0);
                            }
                        }
                    }

                    // Students handled = different students in all my subjects this term
                    using (var cmd = new NpgsqlCommand(
                        @"SELECT COUNT(DISTINCT e.student_id)
                          FROM subject_assignments a
                          JOIN users u ON u.instructor_id = a.instructor_id
                          JOIN enrollment_subjects es ON es.subject_id = a.subject_id
                          JOIN enrollments e ON e.enrollment_id = es.enrollment_id
                                            AND e.school_year = a.school_year AND e.semester = a.semester
                          JOIN students st ON st.student_id = e.student_id
                          WHERE u.username = @u AND u.role = 'Instructor' AND u.is_active
                            AND a.school_year = @sy AND a.semester = @sem AND st.status <> 'Drop'", conn))
                    {
                        cmd.Parameters.AddWithValue("u", Session.Username);
                        cmd.Parameters.AddWithValue("sy", CurrentSchoolYear);
                        cmd.Parameters.AddWithValue("sem", CurrentSemester);
                        studentsHandled = Convert.ToInt64(cmd.ExecuteScalar());
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the dashboard:\n" + ex.Message, "Dashboard");
            }

            lblAssignedSubjectsNum.Text = subjects.ToString();
            lblStudentsHandledNum.Text = studentsHandled.ToString();
            lblGradesPendingNum.Text = pendingTotal.ToString();
            dgvMySubjects.ClearSelection();
        }

        // Clicking "Encode grades" opens the Grades page for that subject
        private void dgvMySubjects_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (dgvMySubjects.Columns[e.ColumnIndex].Name != "actionsCol") return;

            string code = Convert.ToString(dgvMySubjects.Rows[e.RowIndex].Tag);
            if (code == "") return;

            loading = true;
            cmbSchoolYearFilterForGrades.SelectedItem = CurrentSchoolYear;
            cmbSemesterFilterForGrades.SelectedIndex = CurrentSemester - 1;
            FillSubjects(cmbSubjectsFilterForGrades, CurrentSchoolYear, CurrentSemester);
            SelectSubject(cmbSubjectsFilterForGrades, code);
            loading = false;

            LoadGrades();
            ShowPage(GradesPanel);
        }
        // ================= UNSAVED GRADES WARNING =================

        // True when the Grades page shows grades that were typed but not saved yet
        private bool HasUnsavedChanges()
        {
            if (!GradesPanel.Visible) return false;

            dgvGrades.EndEdit();
            foreach (DataGridViewRow row in dgvGrades.Rows)
            {
                if (!(row.Tag is int)) continue;
                int id = (int)row.Tag;
                if (!loadedGrades.ContainsKey(id)) continue;

                string typed = (Convert.ToString(row.Cells["colInputGrades"].Value) ?? "").Trim();
                if (!string.Equals(typed, loadedGrades[id], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        // Asks before unsaved grades are thrown away. true = go ahead (or nothing to lose).
        private bool ConfirmDiscard()
        {
            if (!HasUnsavedChanges()) return true;

            return MessageBox.Show(
                "You have grades that are not saved yet.\nIf you continue, they will be lost.\n\nContinue without saving?",
                "Unsaved grades", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        // Puts the Grades filters back to what they were (after the instructor said No)
        private void RevertGradesFilters()
        {
            loading = true;
            cmbSchoolYearFilterForGrades.SelectedItem = lastGradesYear;
            cmbSemesterFilterForGrades.SelectedIndex = Math.Max(lastGradesSem, 0);
            FillSubjects(cmbSubjectsFilterForGrades, GradesSchoolYear(), GradesSemester());
            SelectSubject(cmbSubjectsFilterForGrades, lastGradesCode);
            loading = false;
        }

        // Closing the window with the X
        private void InstructorDashboard_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (closingConfirmed) return;
            if (!ConfirmDiscard()) e.Cancel = true;
        }

        // ================= GRADES =================

        // Fills the grade table with the students of the chosen subject
        private void LoadGrades()
        {
            dgvGrades.Rows.Clear();
            loadedGrades.Clear();
            lblInvalidInputWarning.Visible = false;

            try
            {
                List<SheetRow> sheet = ReadSheet(SubjectCode(cmbSubjectsFilterForGrades),
                                                 GradesSchoolYear(), GradesSemester());
                foreach (SheetRow s in sheet)
                {
                    string g = GradeText(s);
                    int row = dgvGrades.Rows.Add(s.StudentNo, s.Name, g, s.Remark);
                    dgvGrades.Rows[row].Tag = s.Id;
                    loadedGrades[s.Id] = g;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the grades:\n" + ex.Message, "Grades");
            }

            dgvGrades.ClearSelection();

            // remember what is loaded, in case the instructor cancels a later change
            lastGradesYear = GradesSchoolYear();
            lastGradesSem = cmbSemesterFilterForGrades.SelectedIndex;
            lastGradesCode = SubjectCode(cmbSubjectsFilterForGrades);
        }

        // Turns what was typed into a grade type and value.
        // Allowed: empty, 1.00 to 5.00 (two decimals at most), INC, DRP / DROPPED
        private static bool TryParseGrade(string text, out string type, out string value)
        {
            type = "NONE";
            value = "";
            text = (text ?? "").Trim();
            if (text == "") return true;

            string up = text.ToUpperInvariant();
            if (up == "INC") { type = "INC"; return true; }
            if (up == "DRP" || up == "DROP" || up == "DROPPED") { type = "DROPPED"; return true; }

            decimal d;
            if (!decimal.TryParse(text.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out d))
                return false;
            if (d < 1.00m || d > 5.00m) return false;
            if (Math.Round(d, 2) != d) return false;

            type = "NUMERIC";
            value = d.ToString("0.00", CultureInfo.InvariantCulture);
            return true;
        }

        // Remark shown while typing (the database works out the real one when saved: 3.00 or better = Passed)
        private static string RemarkFor(string type, string value)
        {
            if (type == "NUMERIC")
                return decimal.Parse(value, CultureInfo.InvariantCulture) <= 3.00m ? "Passed" : "Failed";
            if (type == "INC") return "INC";
            if (type == "DROPPED") return "Dropped";
            return "";
        }

        // Called after the instructor finishes typing in a cell
        private void dgvGrades_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (dgvGrades.Columns[e.ColumnIndex].Name != "colInputGrades") return;

            DataGridViewRow row = dgvGrades.Rows[e.RowIndex];
            string text = Convert.ToString(row.Cells["colInputGrades"].Value);
            string type, value;

            if (TryParseGrade(text, out type, out value))
            {
                // show it in a clean form: 2 -> 2.00, inc -> INC
                string clean = type == "NUMERIC" ? value : (type == "INC" ? "INC" : (type == "DROPPED" ? "DRP" : ""));
                row.Cells["colInputGrades"].Value = clean;
                row.Cells["colRemarks"].Value = RemarkFor(type, value);
                row.Cells["colInputGrades"].Style.BackColor = Color.Empty;
            }
            else
            {
                row.Cells["colRemarks"].Value = "";
                row.Cells["colInputGrades"].Style.BackColor = Color.LightCoral;
            }

            UpdateWarning();
        }

        // Shows the warning label while at least one grade is invalid
        private void UpdateWarning()
        {
            foreach (DataGridViewRow row in dgvGrades.Rows)
            {
                string type, value;
                if (!TryParseGrade(Convert.ToString(row.Cells["colInputGrades"].Value), out type, out value))
                {
                    lblInvalidInputWarning.Text = "Invalid grade for " + Convert.ToString(row.Cells["colStudentNameGrade"].Value)
                        + ". Use 1.00 to 5.00, INC or DRP.";
                    lblInvalidInputWarning.Visible = true;
                    return;
                }
            }
            lblInvalidInputWarning.Visible = false;
        }

        // Filters of the Grades page
        private void cmbSchoolYearFilter_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loading) return;
            if (!ConfirmDiscard()) { RevertGradesFilters(); return; }

            loading = true;
            FillSubjects(cmbSubjectsFilterForGrades, GradesSchoolYear(), GradesSemester());
            loading = false;
            LoadGrades();
        }

        private void cmbSemesterFilter_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loading) return;
            if (!ConfirmDiscard()) { RevertGradesFilters(); return; }

            loading = true;
            FillSubjects(cmbSubjectsFilterForGrades, GradesSchoolYear(), GradesSemester());
            loading = false;
            LoadGrades();
        }

        private void cmbSubjectsFilter_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loading) return;
            if (!ConfirmDiscard())
            {
                loading = true;
                SelectSubject(cmbSubjectsFilterForGrades, lastGradesCode);
                loading = false;
                return;
            }
            LoadGrades();
        }

        // Save Grades: saves only the rows that changed. All or nothing.
        private void btnSaveGrades_Click(object sender, EventArgs e)
        {
            dgvGrades.EndEdit();

            // 1. Check every grade first
            List<int> ids = new List<int>();
            List<string> types = new List<string>();
            List<string> values = new List<string>();

            foreach (DataGridViewRow row in dgvGrades.Rows)
            {
                string text = (Convert.ToString(row.Cells["colInputGrades"].Value) ?? "").Trim();
                string type, value;

                if (!TryParseGrade(text, out type, out value))
                {
                    row.Cells["colInputGrades"].Style.BackColor = Color.LightCoral;
                    UpdateWarning();
                    MessageBox.Show("Some grades are not valid, so nothing was saved.\n" +
                        "Use 1.00 to 5.00, INC or DRP.", "Grades");
                    return;
                }

                int id = (int)row.Tag;
                string clean = type == "NUMERIC" ? value : (type == "INC" ? "INC" : (type == "DROPPED" ? "DRP" : ""));
                if (clean == loadedGrades[id]) continue;   // not changed

                ids.Add(id);
                types.Add(type);
                values.Add(value);
            }

            if (ids.Count == 0)
            {
                MessageBox.Show("There are no changes to save.", "Grades");
                return;
            }

            if (MessageBox.Show("Save " + ids.Count + " grade(s)?", "Save grades",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            // 2. Save them in one transaction
            try
            {
                using (var conn = Db.Open())
                using (var tx = conn.BeginTransaction())
                {
                    for (int i = 0; i < ids.Count; i++)
                    {
                        // Works only for subjects assigned to THIS instructor in THIS term
                        using (var cmd = new NpgsqlCommand(
                            @"UPDATE enrollment_subjects
                                 SET grade_type = @type, grade = CAST(NULLIF(@grade, '') AS numeric)
                               WHERE enrollment_subject_id = @id
                                 AND subject_id IN (SELECT a.subject_id
                                                      FROM subject_assignments a
                                                      JOIN users u ON u.instructor_id = a.instructor_id
                                                     WHERE u.username = @u AND u.role = 'Instructor' AND u.is_active
                                                       AND a.school_year = @sy AND a.semester = @sem)
                                 AND enrollment_id IN (SELECT enrollment_id FROM enrollments
                                                        WHERE school_year = @sy AND semester = @sem)", conn, tx))
                        {
                            cmd.Parameters.AddWithValue("type", types[i]);
                            cmd.Parameters.AddWithValue("grade", values[i]);
                            cmd.Parameters.AddWithValue("id", ids[i]);
                            cmd.Parameters.AddWithValue("u", Session.Username);
                            cmd.Parameters.AddWithValue("sy", GradesSchoolYear());
                            cmd.Parameters.AddWithValue("sem", GradesSemester());

                            if (cmd.ExecuteNonQuery() != 1)
                                throw new Exception("You are not allowed to change one of these grades.");
                        }
                    }
                    tx.Commit();
                }

                MessageBox.Show(ids.Count + " grade(s) saved.", "Grades");
                LoadGrades();     // shows the real remarks from the database
                LoadDashboard();  // updates the Grades Pending numbers
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the grades. Nothing was changed.\n" + ex.Message, "Grades");
            }
        }

        // ================= CLASS LISTS =================

        private void LoadClassList()
        {
            guna2DataGridView1.Rows.Clear();
            classRows.Clear();
            classSubjectText = cmbSubjectsFilerForClassLists.Text;
            classTermText = SemesterText(ClassSemester()) + ", " + ClassSchoolYear();

            try
            {
                classRows.AddRange(ReadSheet(SubjectCode(cmbSubjectsFilerForClassLists),
                                             ClassSchoolYear(), ClassSemester()));
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the class list:\n" + ex.Message, "Class Lists");
            }

            int n = 0;
            foreach (SheetRow s in classRows)
            {
                n++;
                guna2DataGridView1.Rows.Add(n, s.StudentNo, s.Name, s.Program, YearText(s.YearLevel));
            }

            lblTotalEnrolledStudents.Text = classRows.Count.ToString();
            guna2DataGridView1.ClearSelection();
        }

        private void cmbSchoolYearFilterForClassLists_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loading) return;
            loading = true;
            FillSubjects(cmbSubjectsFilerForClassLists, ClassSchoolYear(), ClassSemester());
            loading = false;
            LoadClassList();
        }

        private void cmbSemesterFilterForClassLists_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loading) return;
            loading = true;
            FillSubjects(cmbSubjectsFilerForClassLists, ClassSchoolYear(), ClassSemester());
            loading = false;
            LoadClassList();
        }

        private void cmbSubjectsFilerForClassLists_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loading) return;
            LoadClassList();
        }

        // Preview button: print preview of the class list
        private void btnPreview_Click(object sender, EventArgs e)
        {
            LoadClassList();   // always show the latest list
            if (classRows.Count == 0)
            {
                MessageBox.Show("There are no students to show. Choose a subject first.", "Class Lists");
                return;
            }

            using (PrintDocument doc = MakeClassListDocument())
            using (var dlg = new PrintPreviewDialog())
            {
                dlg.Document = doc;
                dlg.Width = 950;
                dlg.Height = 750;
                dlg.ShowDialog(this);
            }
        }

        private PrintDocument MakeClassListDocument()
        {
            PrintDocument doc = new PrintDocument();
            doc.DocumentName = "Class List";
            doc.BeginPrint += (s, a) => printIndex = 0;
            doc.PrintPage += PrintClassListPage;
            return doc;
        }

        // Draws one page of the class list (the header repeats on every page)
        private void PrintClassListPage(object sender, PrintPageEventArgs e)
        {
            Rectangle m = e.MarginBounds;
            float[] width = { 45, 120, 280, 110, 110 };
            float total = 0;
            foreach (float w in width) total += w;
            float k = m.Width / total;

            string[] heads = { "No.", "Student Id", "Student Name", "Program", "Year Level" };

            using (Font titleFont = new Font("Segoe UI", 14, FontStyle.Bold))
            using (Font boldFont = new Font("Segoe UI", 9, FontStyle.Bold))
            using (Font normalFont = new Font("Segoe UI", 9))
            using (StringFormat sf = new StringFormat())
            {
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;

                float y = m.Top;
                e.Graphics.DrawString("VSU Isabel Campus - Class List", titleFont, Brushes.Black, m.Left, y);
                y += 34;
                e.Graphics.DrawString("Subject: " + classSubjectText, normalFont, Brushes.Black, m.Left, y);
                y += 18;
                e.Graphics.DrawString("Term: " + classTermText + "     Instructor: " + myName,
                    normalFont, Brushes.Black, m.Left, y);
                y += 28;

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

                while (printIndex < classRows.Count)
                {
                    if (y + 20 > m.Bottom - 40)
                    {
                        e.HasMorePages = true;   // continue on the next page
                        return;
                    }

                    SheetRow s = classRows[printIndex];
                    string[] cells = { (printIndex + 1).ToString(), s.StudentNo, s.Name, s.Program, YearText(s.YearLevel) };
                    x = m.Left;
                    for (int c = 0; c < cells.Length; c++)
                    {
                        e.Graphics.DrawString(cells[c], normalFont, Brushes.Black,
                            new RectangleF(x, y, width[c] * k - 4, 18), sf);
                        x += width[c] * k;
                    }
                    y += 20;
                    printIndex++;
                }

                y += 8;
                e.Graphics.DrawLine(Pens.Black, m.Left, y, m.Right, y);
                y += 6;
                e.Graphics.DrawString("Enrolled students: " + classRows.Count, boldFont, Brushes.Black, m.Left, y);
                e.HasMorePages = false;
            }
        }

        // Export button: the instructor chooses PDF or CSV
        private void btnExport_Click(object sender, EventArgs e)
        {
            LoadClassList();   // always export the latest list
            if (classRows.Count == 0)
            {
                MessageBox.Show("There are no students to export. Choose a subject first.", "Class Lists");
                return;
            }

            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = "Export class list";
                dlg.Filter = "PDF file (*.pdf)|*.pdf|CSV file (*.csv)|*.csv";
                dlg.FilterIndex = 1;
                dlg.FileName = "Class_List_" + SubjectCode(cmbSubjectsFilerForClassLists).Replace(" ", "");
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                bool asPdf = Path.GetExtension(dlg.FileName).ToLowerInvariant() == ".pdf";
                try
                {
                    if (asPdf) ExportPdf(dlg.FileName);
                    else ExportCsv(dlg.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Could not save the file:\n" + ex.Message, "Class Lists");
                }
            }
        }

        // PDF: uses the "Microsoft Print to PDF" printer that comes with Windows 10 and 11
        private void ExportPdf(string path)
        {
            using (PrintDocument doc = MakeClassListDocument())
            {
                doc.PrinterSettings.PrinterName = "Microsoft Print to PDF";
                if (!doc.PrinterSettings.IsValid)
                {
                    MessageBox.Show("This computer has no \"Microsoft Print to PDF\" printer, so a PDF cannot be made.\n" +
                        "Choose CSV instead, or use Preview and print from there.", "Class Lists");
                    return;
                }

                doc.PrinterSettings.PrintToFile = true;
                doc.PrinterSettings.PrintFileName = path;
                doc.PrintController = new StandardPrintController();   // no "printing..." box
                doc.Print();
            }
            MessageBox.Show("The PDF was saved.", "Class Lists");
        }

        private void ExportCsv(string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Csv("Subject") + "," + Csv(classSubjectText));
            sb.AppendLine(Csv("Term") + "," + Csv(classTermText));
            sb.AppendLine(Csv("Instructor") + "," + Csv(myName));
            sb.AppendLine(Csv("Enrolled students") + "," + Csv(classRows.Count.ToString()));
            sb.AppendLine();
            sb.AppendLine("No.,Student Id,Student Name,Program,Year Level");

            int n = 0;
            foreach (SheetRow s in classRows)
            {
                n++;
                sb.AppendLine(string.Join(",", new string[]
                {
                    Csv(n.ToString()), Csv(s.StudentNo), Csv(s.Name), Csv(s.Program), Csv(YearText(s.YearLevel))
                }));
            }

            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));   // opens correctly in Excel
            MessageBox.Show("The CSV file was saved.", "Class Lists");
        }

        // Puts a value in quotes so commas and quotes inside it do not break the CSV
        private static string Csv(string value)
        {
            return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
        }

        // ================= MENU BUTTONS =================
        private void btnDashboard_Click(object sender, EventArgs e)
        {
            if (!ConfirmDiscard()) return;
            LoadDashboard();
            ShowPage(DashboardPanel);
        }

        private void btnGrades_Click(object sender, EventArgs e)
        {
            if (GradesPanel.Visible) return;   // already here: reloading would erase typed grades
            LoadGrades();
            ShowPage(GradesPanel);
        }

        private void btnClassLists_Click(object sender, EventArgs e)
        {
            if (!ConfirmDiscard()) return;
            LoadClassList();
            ShowPage(ClassListsPanel);
        }

        private void btnLogout_Click(object sender, EventArgs e)
        {
            if (!ConfirmDiscard()) return;

            if (MessageBox.Show("Log out of SIARS?", "Logout",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                closingConfirmed = true;                   // do not ask again while closing
                this.DialogResult = DialogResult.Retry;    // the login screen shows again
                this.Close();
            }
        }

        // ---------- empty handlers (kept so nothing in the Designer breaks) ----------
        private void lblAssignedSubjectsNum_Click(object sender, EventArgs e) { }
        private void lblStudentsHandledNum_Click(object sender, EventArgs e) { }
        private void lblGradesPendingNum_Click(object sender, EventArgs e) { }
        private void lblSemesterAndSchoolYear_Click(object sender, EventArgs e) { }
        private void dgvMySubjects_CellContentClick(object sender, DataGridViewCellEventArgs e) { }
        private void dgvGrades_CellContentClick(object sender, DataGridViewCellEventArgs e) { }
        private void lblInvalidInputWarning_Click(object sender, EventArgs e) { }
        private void lblTotalEnrolledStudents_Click(object sender, EventArgs e) { }
        private void guna2DataGridView1_CellContentClick(object sender, DataGridViewCellEventArgs e) { }
    }
}