using System;
using System.Drawing;
using System.Windows.Forms;
using Npgsql;

namespace Student_Information_and_AcademicRecords_System
{
    // Instructors screen of the Registrar
    partial class Dashboard
    {
        private string selectedInstructorNo = "";   // employee ID of the clicked row
        private string editingInstructorNo = "";    // not empty while editing
        private string instructorFilter = "";       // text of the search box
        private string saveInstructorText = "Save";

        private bool RegistrarCheck()
        {
            if (Session.Role == "Registrar") return true;
            MessageBox.Show("Only the Registrar can do this.", "Access denied");
            return false;
        }

        // ---------- start-up (called from Dashboard_Load) ----------
        private void InitInstructors()
        {
            bool was = isLoading;
            isLoading = true;

            // School years: the one before, the current one, the next one
            cmbSchoolYear.Items.Clear();
            int y;
            if (!int.TryParse(DbSchoolYear.Substring(0, 4), out y)) y = DateTime.Now.Year;
            for (int k = -1; k <= 1; k++)
                cmbSchoolYear.Items.Add((y + k) + "-" + (y + k + 1));
            cmbSchoolYear.SelectedItem = DbSchoolYear;

            cmbSemester.Items.Clear();
            cmbSemester.Items.Add("1st Semester");
            cmbSemester.Items.Add("2nd Semester");
            cmbSemester.SelectedIndex = DbSemester - 1;

            // -= first, so each event is connected exactly once
            cmbSchoolYear.SelectedIndexChanged -= GassignsubjectCB_SelectedIndexChanged;
            cmbSchoolYear.SelectedIndexChanged += GassignsubjectCB_SelectedIndexChanged;
            cmbSemester.SelectedIndexChanged -= cmbSemester_SelectedIndexChanged;
            cmbSemester.SelectedIndexChanged += cmbSemester_SelectedIndexChanged;
            dgvInstructorsLists.CellClick -= InstructorsGrid_CellClick;
            dgvInstructorsLists.CellClick += InstructorsGrid_CellClick;
            dgvInstructorsLists.CellContentClick -= InstructorsGrid_CellContentClick;
            dgvInstructorsLists.CellContentClick += InstructorsGrid_CellContentClick;

            // The Assign button (btnAssign) was connected to the old Grades handler. Disconnect it.
            btnAssign.Click -= gradebtn_Click;
            btnAssign.Click -= btnAssign_Click;
            btnAssign.Click += btnAssign_Click;

            txtSearchInstructor.TextChanged -= txtSearchInstructor_TextChanged;
            txtSearchInstructor.TextChanged += txtSearchInstructor_TextChanged;

            saveInstructorText = btnSaveInstructor.Text;
            FillInstructorSubjectCombo();

            isLoading = was;

            instructorsNamelbl.Text = "No instructor selected";
            LoadInstructorsGrid();
            LoadAssignedSubjects();
        }

        // The sidebar button of this screen calls this
        private void OpenInstructorsPage()
        {
            selectedInstructorNo = "";
            instructorsNamelbl.Text = "No instructor selected";
            ClearInstructorForm();
            LoadInstructorsGrid();
            LoadAssignedSubjects();
            ShowPanel(Instructorspanel);
        }

        // ---------- the Assign button / search box ----------
        private void btnAssign_Click(object sender, EventArgs e)
        {
            AssignSelectedSubject();
        }

        private void txtSearchInstructor_TextChanged(object sender, EventArgs e)
        {
            if (isLoading) return;
            FilterInstructors(txtSearchInstructor.Text);
        }

        // ---------- the term (school year + semester) ----------
        private string SelectedSchoolYear()
        {
            return cmbSchoolYear.Text != "" ? cmbSchoolYear.Text : DbSchoolYear;
        }

        private int SelectedSemesterNumber()
        {
            return cmbSemester.SelectedIndex < 0 ? DbSemester : cmbSemester.SelectedIndex + 1;
        }

        // Subject drop-down: the subjects of the chosen semester
        private void FillInstructorSubjectCombo()
        {
            bool was = isLoading;
            isLoading = true;

            string old = cmbSubjects.Text;
            string sem = SelectedSemesterNumber() == 1 ? "1st" : "2nd";

            cmbSubjects.Items.Clear();
            foreach (string[] s in subjects)
            {
                if (NormalizeLevel(s[4]) == sem)
                    cmbSubjects.Items.Add(s[0] + " - " + s[1]);
            }

            if (old != "" && cmbSubjects.Items.Contains(old)) cmbSubjects.SelectedItem = old;
            else cmbSubjects.SelectedIndex = -1;

            isLoading = was;
        }

        // School year or semester changed
        private void InstructorTermChanged()
        {
            if (isLoading) return;
            FillInstructorSubjectCombo();
            LoadInstructorsGrid();
            LoadAssignedSubjects();
        }

        private void GassignsubjectCB_SelectedIndexChanged(object sender, EventArgs e)
        {
            InstructorTermChanged();
        }

        private void cmbSemester_SelectedIndexChanged(object sender, EventArgs e)
        {
            InstructorTermChanged();
        }

        // ---------- the instructors table ----------
        private void LoadInstructorsGrid()
        {
            DataGridView grid = dgvInstructorsLists;
            SetupGrid(grid, new string[] { "Employee ID", "Last name", "First name",
                                           "Contact no.", "Subjects this term", "Status" });
            AddLinkColumn(grid, "colInsEdit", "Edit");

            DataGridViewLinkColumn toggle = new DataGridViewLinkColumn();
            toggle.Name = "colInsToggle";
            toggle.HeaderText = "Action";
            toggle.UseColumnTextForLinkValue = false;   // Deactivate / Activate is set per row
            grid.Columns.Add(toggle);

            try
            {
                using (var conn = Db.Open())
                using (var cmd = new NpgsqlCommand(
                    @"SELECT i.employee_no, i.last_name, i.first_name, COALESCE(i.contact_number, ''),
                             (SELECT COUNT(*) FROM subject_assignments a
                               WHERE a.instructor_id = i.instructor_id
                                 AND a.school_year = @sy AND a.semester = @sem),
                             CASE WHEN i.is_active THEN 'Active' ELSE 'Inactive' END
                      FROM instructors i
                      WHERE i.employee_no ILIKE @q OR i.last_name ILIKE @q OR i.first_name ILIKE @q
                      ORDER BY i.last_name, i.first_name", conn))
                {
                    cmd.Parameters.AddWithValue("sy", SelectedSchoolYear());
                    cmd.Parameters.AddWithValue("sem", SelectedSemesterNumber());
                    cmd.Parameters.AddWithValue("q", "%" + instructorFilter + "%");
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            string status = r.GetString(5);
                            int idx = grid.Rows.Add(r.GetString(0), r.GetString(1), r.GetString(2),
                                                    r.GetString(3), r.GetInt64(4), status);
                            grid.Rows[idx].Cells["colInsToggle"].Value =
                                status == "Active" ? "Deactivate" : "Activate";
                            if (status != "Active")
                                grid.Rows[idx].DefaultCellStyle.ForeColor = Color.Gray;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the instructors:\n" + ex.Message, "Instructors");
            }

            FitInstructorColumns(grid);

            // keep the clicked instructor highlighted
            if (selectedInstructorNo != "")
            {
                foreach (DataGridViewRow r in grid.Rows)
                {
                    if (Convert.ToString(r.Cells[0].Value) == selectedInstructorNo)
                    {
                        r.Selected = true;
                        grid.CurrentCell = r.Cells[0];
                        instructorsNamelbl.Text = Convert.ToString(r.Cells[1].Value) + ", " +
                                                  Convert.ToString(r.Cells[2].Value);
                        break;
                    }
                }
            }
        }

        // Makes all 8 columns fit inside the table, so none are pushed out of sight.
        // (The shared FitColumns keeps every column as wide as its text, which is too wide here.)
        private void FitInstructorColumns(DataGridView grid)
        {
            if (grid.Columns.Count == 0) return;

            grid.ScrollBars = ScrollBars.Vertical;                       // no sideways scrolling
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;   // long headers wrap
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            // How the free space is shared: the bigger the number, the wider the column
            string[] names = { "col0", "col1", "col2", "col3", "col4", "col5", "colInsEdit", "colInsToggle" };
            float[] weights = { 14, 17, 17, 15, 11, 10, 7, 12 };

            for (int i = 0; i < names.Length; i++)
            {
                DataGridViewColumn c = grid.Columns[names[i]];
                if (c == null) continue;
                c.MinimumWidth = 40;
                c.FillWeight = weights[i];
            }
        }

        // Search box
        private void FilterInstructors(string text)
        {
            instructorFilter = text.Trim();
            LoadInstructorsGrid();
        }

        // Clicking a row selects the instructor
        private void InstructorsGrid_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            DataGridViewRow row = dgvInstructorsLists.Rows[e.RowIndex];
            selectedInstructorNo = Convert.ToString(row.Cells[0].Value);
            instructorsNamelbl.Text = Convert.ToString(row.Cells[1].Value) + ", " +
                                      Convert.ToString(row.Cells[2].Value);
            LoadAssignedSubjects();
        }

        // Edit / Deactivate links
        private void InstructorsGrid_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            DataGridViewRow row = dgvInstructorsLists.Rows[e.RowIndex];
            string col = dgvInstructorsLists.Columns[e.ColumnIndex].Name;

            if (col == "colInsEdit") StartEditInstructor(row);
            else if (col == "colInsToggle") ChangeInstructorActive(row);
        }

        // ---------- the form: add / edit ----------
        private void StartEditInstructor(DataGridViewRow row)
        {
            editingInstructorNo = Convert.ToString(row.Cells[0].Value);
            txtEmployeeID.Text = editingInstructorNo;
            txtEmployeeID.ReadOnly = true;                 // the ID is the key, it cannot change
            txtLastName.Text = Convert.ToString(row.Cells[1].Value);
            txtFirstName.Text = Convert.ToString(row.Cells[2].Value);
            txtContactNumber.Text = Convert.ToString(row.Cells[3].Value);
            btnSaveInstructor.Text = "Update";
        }

        private void ClearInstructorForm()
        {
            editingInstructorNo = "";
            txtEmployeeID.Text = "";
            txtEmployeeID.ReadOnly = false;
            txtLastName.Text = "";
            txtFirstName.Text = "";
            txtContactNumber.Text = "";
            btnSaveInstructor.Text = saveInstructorText;
        }

        private static bool LooksLikePhone(string text)
        {
            foreach (char c in text)
            {
                if (!(char.IsDigit(c) || c == '+' || c == '-' || c == ' ' || c == '(' || c == ')'))
                    return false;
            }
            return true;
        }

        private void btnSaveInstructor_Click(object sender, EventArgs e)
        {
            if (!RegistrarCheck()) return;

            bool editing = editingInstructorNo != "";
            string no = txtEmployeeID.Text.Trim().ToUpper();
            string last = txtLastName.Text.Trim();
            string first = txtFirstName.Text.Trim();
            string contact = txtContactNumber.Text.Trim();

            string error = "";
            if (no == "") error = "Employee ID is required.";
            else if (no.Contains(" ")) error = "The employee ID cannot contain spaces (example: EMP-003).";
            else if (no.Length > 20) error = "The employee ID is too long (20 characters at most).";
            else if (last == "") error = "Last name is required.";
            else if (first == "") error = "First name is required.";
            else if (last.Length > 60 || first.Length > 60) error = "A name is too long (60 characters at most).";
            else if (contact.Length > 20 || !LooksLikePhone(contact))
                error = "The contact number can only have digits, spaces, + and -, up to 20 characters.";

            if (error != "")
            {
                MessageBox.Show(error, "Please check", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                using (var conn = Db.Open())
                using (var cmd = new NpgsqlCommand(editing
                    ? @"UPDATE instructors SET last_name = @last, first_name = @first,
                               contact_number = NULLIF(@contact, '')
                         WHERE employee_no = @no"
                    : @"INSERT INTO instructors (employee_no, last_name, first_name, contact_number)
                        VALUES (@no, @last, @first, NULLIF(@contact, ''))", conn))
                {
                    cmd.Parameters.AddWithValue("no", no);
                    cmd.Parameters.AddWithValue("last", last);
                    cmd.Parameters.AddWithValue("first", first);
                    cmd.Parameters.AddWithValue("contact", contact);
                    cmd.ExecuteNonQuery();
                }
            }
            catch (PostgresException pex)
            {
                if (pex.SqlState == "23505")
                    MessageBox.Show("An instructor with the employee ID " + no + " already exists.",
                        "Please check", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else
                    MessageBox.Show("Could not save:\n" + pex.Message, "Instructors");
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save:\n" + ex.Message, "Instructors");
                return;
            }

            MessageBox.Show(editing ? "The instructor was updated." : last + ", " + first + " was added.", "Saved");

            selectedInstructorNo = no;      // select them, ready to assign subjects
            ClearInstructorForm();
            LoadInstructorsGrid();
            LoadAssignedSubjects();
        }

        // Deactivate / Activate link
        private void ChangeInstructorActive(DataGridViewRow row)
        {
            if (!RegistrarCheck()) return;

            string no = Convert.ToString(row.Cells[0].Value);
            string name = Convert.ToString(row.Cells[1].Value) + ", " + Convert.ToString(row.Cells[2].Value);
            bool activate = Convert.ToString(row.Cells[5].Value) != "Active";

            if (!activate)
            {
                string msg = "Deactivate " + name + "?\nTheir login will also be switched off.";
                if (Convert.ToInt32(row.Cells[4].Value) > 0)
                    msg += "\nThey still have " + row.Cells[4].Value + " subject(s) this term.";
                if (MessageBox.Show(msg, "Deactivate", MessageBoxButtons.YesNo,
                                    MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
            }

            try
            {
                using (var conn = Db.Open())
                using (var tx = conn.BeginTransaction())
                {
                    using (var cmd = new NpgsqlCommand(
                        "UPDATE instructors SET is_active = @a WHERE employee_no = @no", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("a", activate);
                        cmd.Parameters.AddWithValue("no", no);
                        cmd.ExecuteNonQuery();
                    }
                    if (!activate)
                    {
                        using (var cmd = new NpgsqlCommand(
                            @"UPDATE users SET is_active = FALSE
                               WHERE instructor_id = (SELECT instructor_id FROM instructors WHERE employee_no = @no)", conn, tx))
                        {
                            cmd.Parameters.AddWithValue("no", no);
                            cmd.ExecuteNonQuery();
                        }
                    }
                    tx.Commit();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not change the instructor:\n" + ex.Message, "Instructors");
                return;
            }

            if (activate)
                MessageBox.Show(name + " is active again.\nTo let them log in, activate their account in User Accounts.", "Instructors");

            LoadInstructorsGrid();
        }

        // ---------- assigned subjects ----------
        private void LoadAssignedSubjects()
        {
            DataGridView grid = dgvAssignedSubjects;
            SetupGrid(grid, new string[] { "Code", "Title", "Units", "Students" });
            AddLinkColumn(grid, "colRemove", "Remove");

            if (selectedInstructorNo != "")
            {
                try
                {
                    using (var conn = Db.Open())
                    using (var cmd = new NpgsqlCommand(
                        @"SELECT a.assignment_id, sub.subject_code, sub.subject_title, sub.units,
                                 (SELECT COUNT(*) FROM enrollment_subjects es
                                    JOIN enrollments e ON e.enrollment_id = es.enrollment_id
                                    JOIN students st ON st.student_id = e.student_id
                                   WHERE es.subject_id = sub.subject_id
                                     AND e.school_year = a.school_year AND e.semester = a.semester
                                     AND st.status <> 'Drop')
                          FROM subject_assignments a
                          JOIN subjects sub ON sub.subject_id = a.subject_id
                          JOIN instructors i ON i.instructor_id = a.instructor_id
                          WHERE i.employee_no = @no AND a.school_year = @sy AND a.semester = @sem
                          ORDER BY sub.subject_code", conn))
                    {
                        cmd.Parameters.AddWithValue("no", selectedInstructorNo);
                        cmd.Parameters.AddWithValue("sy", SelectedSchoolYear());
                        cmd.Parameters.AddWithValue("sem", SelectedSemesterNumber());
                        using (var r = cmd.ExecuteReader())
                        {
                            while (r.Read())
                            {
                                int idx = grid.Rows.Add(r.GetString(1), r.GetString(2), r.GetInt16(3), r.GetInt64(4));
                                grid.Rows[idx].Tag = r.GetInt32(0);     // the assignment id
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Could not load the assigned subjects:\n" + ex.Message, "Instructors");
                }
            }

            FitColumns(grid);
        }

        // Assign button
        private void AssignSelectedSubject()
        {
            if (!RegistrarCheck()) return;

            if (selectedInstructorNo == "")
            {
                MessageBox.Show("Click an instructor in the table first.", "Assign subject",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (cmbSubjects.SelectedIndex < 0)
            {
                MessageBox.Show("Please choose a subject.", "Assign subject",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string code = cmbSubjects.Text.Split(new string[] { " - " }, StringSplitOptions.None)[0].Trim();
            string sy = SelectedSchoolYear();
            int sem = SelectedSemesterNumber();
            string term = sy + ", " + cmbSemester.Text;

            try
            {
                using (var conn = Db.Open())
                {
                    // Does this subject already have an instructor in this term?
                    string otherNo = null, otherName = null;
                    using (var cmd = new NpgsqlCommand(
                        @"SELECT i.employee_no, i.last_name || ', ' || i.first_name
                          FROM subject_assignments a
                          JOIN subjects sub ON sub.subject_id = a.subject_id
                          JOIN instructors i ON i.instructor_id = a.instructor_id
                          WHERE sub.subject_code = @code AND a.school_year = @sy AND a.semester = @sem", conn))
                    {
                        cmd.Parameters.AddWithValue("code", code);
                        cmd.Parameters.AddWithValue("sy", sy);
                        cmd.Parameters.AddWithValue("sem", sem);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (r.Read()) { otherNo = r.GetString(0); otherName = r.GetString(1); }
                        }
                    }

                    if (otherNo != null)
                    {
                        MessageBox.Show(otherNo == selectedInstructorNo
                            ? code + " is already assigned to this instructor for " + term + "."
                            : code + " is already assigned to " + otherName + " for " + term +
                              ".\nRemove it from them first.",
                            "Assign subject", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    int rows;
                    using (var cmd = new NpgsqlCommand(
                        @"INSERT INTO subject_assignments (instructor_id, subject_id, school_year, semester)
                          SELECT i.instructor_id, sub.subject_id, @sy, @sem
                          FROM instructors i CROSS JOIN subjects sub
                          WHERE i.employee_no = @no AND i.is_active AND sub.subject_code = @code", conn))
                    {
                        cmd.Parameters.AddWithValue("sy", sy);
                        cmd.Parameters.AddWithValue("sem", sem);
                        cmd.Parameters.AddWithValue("no", selectedInstructorNo);
                        cmd.Parameters.AddWithValue("code", code);
                        rows = cmd.ExecuteNonQuery();
                    }

                    if (rows == 0)
                    {
                        MessageBox.Show("This instructor is inactive. Activate them first.",
                            "Assign subject", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }
            }
            catch (PostgresException pex)
            {
                if (pex.SqlState == "23505")
                    MessageBox.Show(code + " already has an instructor for " + term + ".", "Assign subject");
                else
                    MessageBox.Show("Could not assign:\n" + pex.Message, "Assign subject");
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not assign:\n" + ex.Message, "Assign subject");
                return;
            }

            MessageBox.Show(code + " was assigned to " + instructorsNamelbl.Text + " for " + term + ".", "Saved");
            cmbSubjects.SelectedIndex = -1;
            LoadAssignedSubjects();
            LoadInstructorsGrid();
        }

        // Remove link in the assigned subjects table
        private void dgvAssignedSubjects_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (dgvAssignedSubjects.Columns[e.ColumnIndex].Name != "colRemove") return;
            if (!RegistrarCheck()) return;

            DataGridViewRow row = dgvAssignedSubjects.Rows[e.RowIndex];
            if (row.Tag == null) return;

            int id = Convert.ToInt32(row.Tag);
            string code = Convert.ToString(row.Cells[0].Value);
            int count = Convert.ToInt32(row.Cells[3].Value);

            string msg = "Remove " + code + " from " + instructorsNamelbl.Text + "?";
            if (count > 0) msg += "\n" + count + " student(s) are enrolled in it.";
            if (MessageBox.Show(msg, "Remove subject", MessageBoxButtons.YesNo,
                                MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                using (var conn = Db.Open())
                using (var cmd = new NpgsqlCommand("DELETE FROM subject_assignments WHERE assignment_id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("id", id);
                    cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not remove:\n" + ex.Message, "Remove subject");
                return;
            }

            LoadAssignedSubjects();
            LoadInstructorsGrid();
        }

        // ---------- reports: pick the subject in a small window ----------
        // Returns "IT 101 - Introduction to Computing", or "" if cancelled
        private string AskReportSubject()
        {
            using (Form f = new Form())
            {
                f.Text = "Choose a subject";
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.ClientSize = new Size(420, 125);

                Label label = new Label();
                label.Text = "Subject:";
                label.Left = 15; label.Top = 15; label.AutoSize = true;

                ComboBox box = new ComboBox();
                box.Left = 15; box.Top = 40; box.Width = 390;
                box.DropDownStyle = ComboBoxStyle.DropDownList;
                foreach (string[] s in subjects) box.Items.Add(s[0] + " - " + s[1]);
                if (box.Items.Count > 0) box.SelectedIndex = 0;

                Button ok = new Button();
                ok.Text = "OK"; ok.Left = 230; ok.Top = 85; ok.Width = 85;
                ok.DialogResult = DialogResult.OK;

                Button cancel = new Button();
                cancel.Text = "Cancel"; cancel.Left = 320; cancel.Top = 85; cancel.Width = 85;
                cancel.DialogResult = DialogResult.Cancel;

                f.Controls.Add(label);
                f.Controls.Add(box);
                f.Controls.Add(ok);
                f.Controls.Add(cancel);
                f.AcceptButton = ok;
                f.CancelButton = cancel;

                if (f.ShowDialog(this) != DialogResult.OK || box.SelectedIndex < 0) return "";
                return box.Text;
            }
        }
    }
}