using System;
using System.Windows.Forms;
using Npgsql;

namespace Student_Information_and_AcademicRecords_System
{
    // User Accounts screen of the Registrar
    partial class Dashboard
    {
        private bool OnlyRegistrar()
        {
            if (Session.Role == "Registrar") return true;
            MessageBox.Show("Only the Registrar can manage accounts.", "Access denied");
            return false;
        }

        // 10 random letters and digits (no look-alike characters such as 0, O, l, 1)
        private static string NewTempPassword()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
            byte[] bytes = new byte[10];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create())
                rng.GetBytes(bytes);
            var sb = new System.Text.StringBuilder();
            foreach (byte b in bytes) sb.Append(chars[b % chars.Length]);
            return sb.ToString();
        }

        // Call once when the form opens (Dashboard_Load)
        private void InitUserAccounts()
        {
            cmbUserRole.Items.Clear();
            cmbUserRole.Items.AddRange(new object[] { "Registrar", "Instructor", "Student" });
            cmbUserRole.SelectedIndex = -1;

            cmbAccountStatus.Items.Clear();
            cmbAccountStatus.Items.AddRange(new object[] { "Active", "Inactive" });
            cmbAccountStatus.SelectedIndex = 0;

            txtPassword.UseSystemPasswordChar = true;          // hide the typing
            btnConfirmPassword.UseSystemPasswordChar = true;
            txtUserOwner.Enabled = false;

            LoadUsersGrid();
        }

        // ----- the table -----
        private void LoadUsersGrid()
        {
            DataGridView grid = guna2DataGridView1;
            SetupGrid(grid, new string[] { "Username", "Role", "ID no.", "Name", "Status" });
            AddLinkColumn(grid, "colReset", "Reset password");

            DataGridViewLinkColumn toggle = new DataGridViewLinkColumn();
            toggle.Name = "colToggle";
            toggle.HeaderText = "Account";
            toggle.UseColumnTextForLinkValue = false;   // text is set per row
            grid.Columns.Add(toggle);

            string pattern = "%" + txtSearchUser.Text.Trim() + "%";

            try
            {
                using (var conn = Db.Open())
                using (var cmd = new NpgsqlCommand(
                    @"SELECT u.username, u.role,
                             COALESCE(i.employee_no, s.student_no, ''),
                             COALESCE(i.last_name || ', ' || i.first_name,
                                      s.last_name || ', ' || s.first_name, ''),
                             CASE WHEN NOT u.is_active THEN 'Inactive'
                                  WHEN u.locked_until IS NOT NULL AND u.locked_until > now() THEN 'Locked'
                                  ELSE 'Active' END
                      FROM users u
                      LEFT JOIN instructors i ON i.instructor_id = u.instructor_id
                      LEFT JOIN students s ON s.student_id = u.student_id
                      WHERE u.username ILIKE @q
                         OR COALESCE(i.last_name || ' ' || i.first_name,
                                     s.last_name || ' ' || s.first_name, '') ILIKE @q
                      ORDER BY u.role, u.username", conn))
                {
                    cmd.Parameters.AddWithValue("q", pattern);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            string status = r.GetString(4);
                            int idx = grid.Rows.Add(r.GetString(0), r.GetString(1),
                                                    r.GetString(2), r.GetString(3), status);
                            grid.Rows[idx].Cells["colToggle"].Value =
                                status == "Inactive" ? "Activate" :
                                (status == "Locked" ? "Unlock" : "Deactivate");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the accounts:\n" + ex.Message, "User Accounts");
            }

            FitColumns(grid);
        }

        // Typing in the search box
        private void txtSearchUser_TextChanged(object sender, EventArgs e)
        {
            if (isLoading) return;
            LoadUsersGrid();
        }

        // ----- the form -----
        // The role decides what the "owner" box needs
        private void cmbUserRole_SelectedIndexChanged(object sender, EventArgs e)
        {
            txtUserOwner.Text = "";
            string role = cmbUserRole.Text;

            if (role == "Instructor")
            {
                txtUserOwner.Enabled = true;
                txtUserOwner.PlaceholderText = "Employee no. (example: EMP-001)";
            }
            else if (role == "Student")
            {
                txtUserOwner.Enabled = true;
                txtUserOwner.PlaceholderText = "Student no. (example: 24-1-00339)";
            }
            else
            {
                txtUserOwner.Enabled = false;
                txtUserOwner.PlaceholderText = "Not needed for a Registrar";
            }
        }

        private void ClearAccountForm()
        {
            cmbUserRole.SelectedIndex = -1;
            txtUserOwner.Text = "";
            txtUserOwner.Enabled = false;
            txtUsername.Text = "";
            txtPassword.Text = "";
            btnConfirmPassword.Text = "";
            cmbAccountStatus.SelectedIndex = 0;
        }

        private void btnClearFields_Click(object sender, EventArgs e)
        {
            ClearAccountForm();
        }

        // Save button: create the account
        private void btnSaveNewAccount_Click(object sender, EventArgs e)
        {
            if (!OnlyRegistrar()) return;

            string role = cmbUserRole.Text;
            string owner = txtUserOwner.Text.Trim();
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;
            string confirm = btnConfirmPassword.Text;
            bool active = cmbAccountStatus.Text != "Inactive";

            // 1. Check the form
            string error = "";
            if (role == "")
                error = "Please choose the role.";
            else if (role != "Registrar" && owner == "")
                error = role == "Instructor" ? "Enter the instructor's employee number."
                                             : "Enter the student's number.";
            else if (username.Length < 4 || username.Length > 50)
                error = "The username must be 4 to 50 characters.";
            else if (username.Contains(" "))
                error = "The username cannot contain spaces.";
            else if (password.Length < 8)
                error = "The password must be at least 8 characters.";
            else if (password == username)
                error = "The password cannot be the same as the username.";
            else if (password != confirm)
                error = "The two passwords do not match.";

            if (error != "")
            {
                MessageBox.Show(error, "Please check", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 2. Save it. The password is hashed by PostgreSQL (crypt + gen_salt).
            string sql;
            if (role == "Registrar")
                sql = @"INSERT INTO users (username, password_hash, role, is_active, must_change_password)
                        VALUES (@u, crypt(@p, gen_salt('bf')), 'Registrar', @active, TRUE)";
            else if (role == "Instructor")
                sql = @"INSERT INTO users (username, password_hash, role, instructor_id, is_active, must_change_password)
                        SELECT @u, crypt(@p, gen_salt('bf')), 'Instructor', instructor_id, @active, TRUE
                        FROM instructors WHERE employee_no = @owner AND is_active";
            else
                sql = @"INSERT INTO users (username, password_hash, role, student_id, is_active, must_change_password)
                        SELECT @u, crypt(@p, gen_salt('bf')), 'Student', student_id, @active, TRUE
                        FROM students WHERE student_no = @owner";

            int rows;
            try
            {
                using (var conn = Db.Open())
                using (var cmd = new NpgsqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("u", username);
                    cmd.Parameters.AddWithValue("p", password);
                    cmd.Parameters.AddWithValue("active", active);
                    if (role != "Registrar") cmd.Parameters.AddWithValue("owner", owner);
                    rows = cmd.ExecuteNonQuery();
                }
            }
            catch (PostgresException pex)
            {
                if (pex.SqlState == "23505")
                    MessageBox.Show("This username is already taken, or this person already has an account.",
                        "Please check", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else
                    MessageBox.Show("Could not save the account:\n" + pex.Message, "User Accounts");
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the account:\n" + ex.Message, "User Accounts");
                return;
            }

            if (rows == 0)
            {
                MessageBox.Show(role == "Instructor"
                    ? "No active instructor has the employee number " + owner + "."
                    : "No student has the number " + owner + ".",
                    "Please check", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show("Account \"" + username + "\" was created.", "Saved");
            ClearAccountForm();
            LoadUsersGrid();
        }

        // ----- links in the table -----
        private void guna2DataGridView1_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            DataGridView grid = guna2DataGridView1;
            string colName = grid.Columns[e.ColumnIndex].Name;
            string username = Convert.ToString(grid.Rows[e.RowIndex].Cells[0].Value);
            string status = Convert.ToString(grid.Rows[e.RowIndex].Cells[4].Value);

            if (colName == "colReset")
            {
                ResetUserPassword(username);
            }
            else if (colName == "colToggle")
            {
                if (status == "Locked") UnlockUser(username);
                else ChangeUserActive(username, status == "Inactive");   // Inactive -> activate
            }
        }

        private void ResetUserPassword(string username)
        {
            if (!OnlyRegistrar()) return;

            if (MessageBox.Show("Reset the password of \"" + username + "\"?\n" +
                "A new temporary password will be created.", "Reset password",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            string temp = NewTempPassword();
            int rows;
            try
            {
                using (var conn = Db.Open())
                using (var cmd = new NpgsqlCommand(
                    @"UPDATE users
                         SET password_hash = crypt(@p, gen_salt('bf')),
                             must_change_password = TRUE,
                             failed_attempts = 0, locked_until = NULL, lock_level = 0
                       WHERE username = @u", conn))
                {
                    cmd.Parameters.AddWithValue("p", temp);
                    cmd.Parameters.AddWithValue("u", username);
                    rows = cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not reset the password:\n" + ex.Message, "Reset password");
                return;
            }

            if (rows == 0) { MessageBox.Show("Account not found.", "Reset password"); return; }

            try { Clipboard.SetText(temp); } catch { }

            MessageBox.Show("Temporary password for " + username + ":\n\n" + temp +
                "\n\nIt was copied to the clipboard. It is shown only once. " +
                "Give it to the user in person.", "Password reset");
            LoadUsersGrid();
        }

        private void UnlockUser(string username)
        {
            if (!OnlyRegistrar()) return;
            try
            {
                using (var conn = Db.Open())
                using (var cmd = new NpgsqlCommand(
                    "UPDATE users SET failed_attempts = 0, locked_until = NULL, lock_level = 0 WHERE username = @u", conn))
                {
                    cmd.Parameters.AddWithValue("u", username);
                    cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not unlock:\n" + ex.Message, "User Accounts");
                return;
            }
            LoadUsersGrid();
        }

        private void ChangeUserActive(string username, bool activate)
        {
            if (!OnlyRegistrar()) return;

            if (!activate && username == Session.Username)
            {
                MessageBox.Show("You cannot deactivate the account you are logged in with.",
                    "User Accounts", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!activate && MessageBox.Show("Deactivate \"" + username + "\"? They will no longer be able to log in.",
                "Deactivate", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            int rows;
            try
            {
                using (var conn = Db.Open())
                using (var cmd = new NpgsqlCommand(
                    @"UPDATE users SET is_active = @active
                       WHERE username = @u
                         AND (@active OR role <> 'Registrar'
                              OR EXISTS (SELECT 1 FROM users r
                                          WHERE r.role = 'Registrar' AND r.is_active AND r.username <> @u))", conn))
                {
                    cmd.Parameters.AddWithValue("active", activate);
                    cmd.Parameters.AddWithValue("u", username);
                    rows = cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not change the account:\n" + ex.Message, "User Accounts");
                return;
            }

            if (rows == 0)
                MessageBox.Show("At least one active Registrar account must remain.",
                    "User Accounts", MessageBoxButtons.OK, MessageBoxIcon.Warning);

            LoadUsersGrid();
        }
    }
}