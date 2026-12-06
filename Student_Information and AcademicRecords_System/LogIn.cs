using Npgsql;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace Student_Information_and_AcademicRecords_System
{

    public partial class LogIn : Form
    {
        // ---------- lock countdown ----------
        private System.Windows.Forms.Timer lockTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        private DateTime lockEnd;
        private string lockedUser;
        private string loginText = "Login";

        private static string Mmss(int totalSeconds)
        {
            return (totalSeconds / 60).ToString("00") + ":" + (totalSeconds % 60).ToString("00");
        }

        private void StartLock(string user, int seconds)
        {
            lockedUser = user;
            lockEnd = DateTime.Now.AddSeconds(seconds);
            LoginButton.Enabled = false;
            LockTick(null, null);
            lockTimer.Start();
        }

        private void LockTick(object sender, EventArgs e)
        {
            int left = (int)Math.Ceiling((lockEnd - DateTime.Now).TotalSeconds);
            if (left <= 0) { EndLock(); return; }
            LoginButton.Text = "Locked " + Mmss(left);
        }

        private void EndLock()
        {
            lockTimer.Stop();
            lockedUser = null;
            LoginButton.Enabled = true;
            LoginButton.Text = loginText;
        }

        public LogIn()
        {
            InitializeComponent();
            loginText = LoginButton.Text;       // remember the button's original text
            lockTimer.Tick += LockTick;
            this.AcceptButton = LoginButton;    // pressing Enter clicks Login
        }

        private void Loginpanel_Paint(object sender, PaintEventArgs e)
        {

        }

        private void PasswordTB_TextChanged(object sender, EventArgs e)
        {

        }

        private void UsernameTB_TextChanged(object sender, EventArgs e)
        {
            // the lock belongs to one account: typing another username re-enables the button
            if (lockedUser != null && UsernameTB.Text.Trim() != lockedUser) EndLock();
        }

        private void LoginButton_Click(object sender, EventArgs e)
        {
            string username = UsernameTB.Text.Trim();
            string password = PasswordTB.Text;

            if (username == "" || password == "")
            {
                MessageBox.Show("Please enter your username and password.", "Login");
                return;
            }

            string role = null;
            try
            {
                using (var conn = Db.Open())
                {
                    bool found = false, active = false, locked = false, passwordOk = false;
                    int lockSecs = 0;

                    // 1. Look up the account (also returns the seconds left on any lock)
                    using (var cmd = new NpgsqlCommand(
                        @"SELECT role, is_active,
                         (locked_until IS NOT NULL AND locked_until > now()),
                         (password_hash = crypt(@password, password_hash)),
                         COALESCE(CEIL(EXTRACT(EPOCH FROM (locked_until - now()))), 0)::int
                  FROM users WHERE username = @username", conn))
                    {
                        cmd.Parameters.AddWithValue("username", username);
                        cmd.Parameters.AddWithValue("password", password);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (r.Read())
                            {
                                found = true;
                                role = r.GetString(0);
                                active = r.GetBoolean(1);
                                locked = r.GetBoolean(2);
                                passwordOk = r.GetBoolean(3);
                                lockSecs = r.GetInt32(4);
                            }
                        }
                    }

                    // 2. Unknown username
                    if (!found)
                    {
                        MessageBox.Show("Wrong username or password.", "Login",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        PasswordTB.Clear();
                        return;
                    }

                    // 3. Locked: show the real time left and start the countdown
                    if (locked)
                    {
                        StartLock(username, lockSecs);
                        MessageBox.Show("This account is locked. Try again in " + Mmss(lockSecs) + ".",
                            "Account locked", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                        PasswordTB.Clear();
                        return;
                    }

                    // 4. Wrong password: stage 1 = 5 tries -> 5 min, stage 2 = 2 tries -> 8 min, stage 3 = 10 tries -> 20 min
                    if (!passwordOk)
                    {
                        bool nowLocked = false; int attempts = 0, level = 0, secs = 0;
                        using (var cmd = new NpgsqlCommand(
                            @"UPDATE users SET
                        failed_attempts = CASE WHEN failed_attempts + 1 >=
                                               (CASE lock_level WHEN 0 THEN 5 WHEN 1 THEN 2 ELSE 10 END)
                                          THEN 0 ELSE failed_attempts + 1 END,
                        locked_until    = CASE WHEN failed_attempts + 1 >=
                                               (CASE lock_level WHEN 0 THEN 5 WHEN 1 THEN 2 ELSE 10 END)
                                          THEN now() + (CASE lock_level WHEN 0 THEN 5 WHEN 1 THEN 8 ELSE 20 END)
                                               * interval '1 minute'
                                          ELSE locked_until END,
                        lock_level      = CASE WHEN failed_attempts + 1 >=
                                               (CASE lock_level WHEN 0 THEN 5 WHEN 1 THEN 2 ELSE 10 END)
                                          THEN LEAST(lock_level + 1, 2) ELSE lock_level END
                      WHERE username = @username
                      RETURNING failed_attempts,
                                (locked_until IS NOT NULL AND locked_until > now()),
                                lock_level,
                                COALESCE(CEIL(EXTRACT(EPOCH FROM (locked_until - now()))), 0)::int", conn))
                        {
                            cmd.Parameters.AddWithValue("username", username);
                            using (var r = cmd.ExecuteReader())
                            {
                                if (r.Read())
                                {
                                    attempts = r.GetInt32(0); nowLocked = r.GetBoolean(1);
                                    level = r.GetInt32(2); secs = r.GetInt32(3);
                                }
                            }
                        }

                        if (nowLocked)
                        {
                            StartLock(username, secs);
                            MessageBox.Show("Too many failed attempts. This account is locked for " + Mmss(secs) + ".",
                                "Account locked", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                        }
                        else
                        {
                            int limit = level == 0 ? 5 : (level == 1 ? 2 : 10);
                            MessageBox.Show("Wrong username or password.\nAttempts left: " + (limit - attempts),
                                "Login", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }

                        PasswordTB.Clear();
                        PasswordTB.Focus();
                        return;
                    }

                    // 5. Correct password but deactivated account
                    if (!active)
                    {
                        MessageBox.Show("This account is deactivated. Please contact the Registrar.", "Login");
                        PasswordTB.Clear();
                        return;
                    }

                    // 6. Success: reset the counters and the stage
                    using (var cmd = new NpgsqlCommand(
                        "UPDATE users SET failed_attempts = 0, locked_until = NULL, lock_level = 0 WHERE username = @username", conn))
                    {
                        cmd.Parameters.AddWithValue("username", username);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Cannot reach the database:\n" + ex.Message, "Login");
                return;
            }

            Session.Username = username;
            Session.Role = role;

            Form view;
            if (role == "Registrar")
            {
                view = new Dashboard();
            }
            else if (role == "Student")
            {
                view = new StudentDashboard();
            }
            else if (role == "Instructor")
            {
                view = new InstructorDashboard();
            }
            else
            {
                MessageBox.Show("Unknown role: " + role, "Login");
                return;
            }

            this.Hide();
            DialogResult result2 = view.ShowDialog();
            view.Dispose();

            Session.Clear();
            UsernameTB.Clear();
            PasswordTB.Clear();
            if (result2 == DialogResult.Retry) { this.Show(); UsernameTB.Focus(); }
            else Application.Exit();
        }

        private void Forgotaccountlabel_Click(object sender, EventArgs e)
        {

        }
    }
}