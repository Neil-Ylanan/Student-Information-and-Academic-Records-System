using Guna.UI2.WinForms;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace Student_Information_and_AcademicRecords_System
{
    public partial class Dashboard : Form
    {
        // =====================================================================
        //  PART 1: SAMPLE DATA
        //  Real systems read these from a database. For now we keep everything
        //  in simple lists so the screens look like the mockups.
        //  Each row is a string[] (an array of text values).
        // =====================================================================

        // Students: one row holds ALL details of one student.
        //  [0]=Student no   [1]=Full name (built from last/first/middle)
        //  [2]=Program code [3]=Year        [4]=Status (Enrolled / Not enrolled / Archived)
        //  [5]=Units enrolled   [6]=Enrollment status
        //  [7]=Last name  [8]=First name  [9]=Middle name
        //  [10]=Birth date  [11]=Sex  [12]=Address  [13]=Contact
        //  [14]=Guardian name  [15]=Guardian contact  [16]=Civil status
        List<string[]> students = new List<string[]>();

        // Student numbers in the order they were enrolled. The newest
        // enrollment is at the top (index 0). The Dashboard's
        // "Recent enrollments" table reads this list.
        List<string> recentEnrollNos = new List<string>();

        // Programs: [0]=Code, [1]=Name, [2]=Status
        List<string[]> programs = new List<string[]>();

        // Subjects: [0]=Code, [1]=Title, [2]=Units, [3]=Year, [4]=Sem,
        //           [5]=Program it belongs to ("ALL" means every program)
        List<string[]> subjects = new List<string[]>();

        // Academic record of Juan Dela Cruz (parallel arrays: same index = same subject)
        string[] recCodes = { "IT 101", "IT 102", "GE 101" };
        string[] recTitles = { "Introduction to Computing", "Computer Programming 1", "Understanding the Self" };
        int[] recUnits = { 3, 3, 3 };
        double[] recGrades = { 1.50, 2.00, 1.75 };

        // Text shown in the "A.Y." label
        string schoolYearText = "A.Y. 2026-2027 \u00B7 1st Semester";

        // True while the form is still filling the combo boxes.
        // It stops the combo box events from running before the form is ready.
        bool isLoading = false;

        // What the student form is doing right now: "add", "view" or "edit"
        string formMode = "add";

        // Student number of the student being viewed/edited
        string editingStudentNo = "";

        // Column positions inside a student row (easier to read than 0,1,2...)
        const int S_NO = 0;
        const int S_NAME = 1;
        const int S_PROGRAM = 2;
        const int S_YEAR = 3;
        const int S_STATUS = 4;
        const int S_UNITS = 5;
        const int S_ENROLL = 6;
        const int S_LAST = 7;
        const int S_FIRST = 8;
        const int S_MIDDLE = 9;
        const int S_BIRTH = 10;
        const int S_SEX = 11;
        const int S_ADDRESS = 12;
        const int S_CONTACT = 13;
        const int S_GUARDIAN = 14;
        const int S_GUARDIANCONTACT = 15;
        const int S_CIVIL = 16;

        // =====================================================================
        //  PART 2: FORM START-UP
        // =====================================================================
        public Dashboard()
        {
            InitializeComponent();

            // Tell the form to run Dashboard_Load when it opens
            this.Load += Dashboard_Load;

            // Run Dashboard_Shown after the form appears on screen
            this.Shown += Dashboard_Shown;

            // "Add Student" button inside the Students screen
            // NOTE: AddStudentList is the button name from the Designer.
            // If you get a red underline, rename it to your button's name.
            AddStudentList.Click += AddStudentList_Click;
        }

        // Runs once when the form opens. It fills every screen with data.
        private void Dashboard_Load(object sender, EventArgs e)
        {
            isLoading = true;

            CreateSampleData();
            FillComboBoxes();

            LoadDashboardPage();
            LoadStudentsGrid();
            LoadProgramsGrid();
            LoadSubjectsGrid();
            LoadAvailableSubjects();
            LoadAcademicRecord(students[0]);
            LoadReportsGrid();

            SchoolYearlabel.Text = schoolYearText;

            // The student box on the Enrollment screen is for TYPING a
            // student name. It is checked when "Confirm Enrollment" is pressed.
            txtEnrollSearch.PlaceholderText = "Type student name";

            isLoading = false;

            // Show the Dashboard screen first
            ShowPanel(DashboardPanel);
        }

        // Runs right after the form appears. The tables are measured again here
        // so every column fits its text and the tables fill their boxes.
        private void Dashboard_Shown(object sender, EventArgs e)
        {
            FitColumns(dgvStudents);
            FitColumns(Studentlistdgv);
            FitColumns(Programsdgv);
            FitColumns(Subjectsdgv);
            FitColumns(AvailableSubjectsDGV);
            FitColumns(acadrecdgv);
            FitColumns(Reportdgv);
        }

        // Adds the sample rows to the lists from PART 1
        private void CreateSampleData()
        {
            // ----- Students (see PART 1 for what each number means) -----
            students.Add(new string[] {
                "2026-0001", "Dela Cruz, Juan A.", "BSIT", "1st", "Enrolled", "21", "Confirmed",
                "Dela Cruz", "Juan", "A", "2007-05-14", "Male", "Brgy. Poblacion, Isabel, Leyte",
                "0917-111-2222", "Maria Dela Cruz", "0917-333-4444", "Single" });

            students.Add(new string[] {
                "2026-0002", "Reyes, Ana M.", "BSCS", "2nd", "Enrolled", "18", "Confirmed",
                "Reyes", "Ana", "M", "2006-09-02", "Female", "Brgy. San Roque, Isabel, Leyte",
                "0918-222-3333", "Pedro Reyes", "0918-444-5555", "Single" });

            students.Add(new string[] {
                "2026-0003", "Santos, Mark L.", "BSBA", "3rd", "Enrolled", "24", "Confirmed",
                "Santos", "Mark", "L", "2005-01-21", "Male", "Brgy. Tabunok, Merida, Leyte",
                "0919-333-4444", "Rosa Santos", "0919-555-6666", "Single" });

            students.Add(new string[] {
                "2026-0004", "Garcia, Liza P.", "BSIT", "4th", "Enrolled", "0", "",
                "Garcia", "Liza", "P", "2004-11-30", "Female", "Brgy. Libertad, Isabel, Leyte",
                "0920-444-5555", "Jose Garcia", "0920-666-7777", "Single" });

            // ----- Programs -----
            programs.Add(new string[] { "BSIT", "BS Information Technology", "Active" });
            programs.Add(new string[] { "BSCS", "BS Computer Science", "Active" });
            programs.Add(new string[] { "BSBA", "BS Business Administration", "Active" });

            // ----- Subjects -----
            subjects.Add(new string[] { "IT 101", "Introduction to Computing", "3", "1st", "1st", "BSIT" });
            subjects.Add(new string[] { "IT 102", "Computer Programming 1", "3", "1st", "1st", "BSIT" });
            subjects.Add(new string[] { "GE 101", "Understanding the Self", "3", "1st", "1st", "ALL" });
            // Extra 4th year BSIT subjects so you can test enrolling Garcia, Liza
            subjects.Add(new string[] { "IT 401", "Capstone Project 1", "3", "4th", "1st", "BSIT" });
            subjects.Add(new string[] { "IT 402", "Systems Administration", "3", "4th", "1st", "BSIT" });

            // Students who are already enrolled (same order as the mockup)
            recentEnrollNos.Add("2026-0001");
            recentEnrollNos.Add("2026-0002");
            recentEnrollNos.Add("2026-0003");
        }

        // Fills every combo box (drop-down list) with its choices
        private void FillComboBoxes()
        {
            // Students screen: program filter
            Programfiltercb.Items.Clear();
            Programfiltercb.Items.Add("All programs");
            foreach (string[] p in programs)
            {
                Programfiltercb.Items.Add(p[0]);
            }
            Programfiltercb.SelectedIndex = 0;

            // Students screen: year level filter
            yearlevelfiltercb.Items.Clear();
            yearlevelfiltercb.Items.Add("All year levels");
            yearlevelfiltercb.Items.Add("1st");
            yearlevelfiltercb.Items.Add("2nd");
            yearlevelfiltercb.Items.Add("3rd");
            yearlevelfiltercb.Items.Add("4th");
            yearlevelfiltercb.SelectedIndex = 0;

            // Enrollment screen: academic year
            // NOTE: enrollmentacadyearCB is assumed to be the "Academic Year" box.
            enrollmentacadyearCB.Items.Clear();
            enrollmentacadyearCB.Items.Add("2026-2027");
            enrollmentacadyearCB.Items.Add("2027-2028");
            enrollmentacadyearCB.SelectedIndex = 0;

            // Enrollment screen: semester
            StudenttermSemesterCB.Items.Clear();
            StudenttermSemesterCB.Items.Add("1st Semester");
            StudenttermSemesterCB.Items.Add("2nd Semester");
            StudenttermSemesterCB.SelectedIndex = 0;

            // Enrollment screen: program
            StudenttermProgramCB.Items.Clear();
            foreach (string[] p in programs)
            {
                StudenttermProgramCB.Items.Add(p[0]);
            }
            StudenttermProgramCB.SelectedIndex = 0;

            // Enrollment screen: year level
            StudenttermYearlabelCB.Items.Clear();
            StudenttermYearlabelCB.Items.Add("1st Year");
            StudenttermYearlabelCB.Items.Add("2nd Year");
            StudenttermYearlabelCB.Items.Add("3rd Year");
            StudenttermYearlabelCB.Items.Add("4th Year");
            StudenttermYearlabelCB.SelectedIndex = 0;

            // ----- Student form (Add / View / Edit) -----
            // The program box shows the full program NAME, so the list
            // always matches the Programs screen.
            ProgramTB.Items.Clear();
            foreach (string[] p in programs)
            {
                ProgramTB.Items.Add(p[1]);
            }

            YearCB.Items.Clear();
            YearCB.Items.Add("1st");
            YearCB.Items.Add("2nd");
            YearCB.Items.Add("3rd");
            YearCB.Items.Add("4th");

            SexCB.Items.Clear();
            SexCB.Items.Add("Male");
            SexCB.Items.Add("Female");

            // StatusCB on the form is the civil status
            StatusCB.Items.Clear();
            StatusCB.Items.Add("Single");
            StatusCB.Items.Add("Married");
            StatusCB.Items.Add("Widowed");
        }

        // =====================================================================
        //  PART 3: HELPERS (used by many screens)
        // =====================================================================

        // Removes old rows/columns, then creates new text columns from headers.
        private void SetupGrid(DataGridView grid, string[] headers)
        {
            grid.Rows.Clear();
            grid.Columns.Clear();

            for (int i = 0; i < headers.Length; i++)
            {
                grid.Columns.Add("col" + i, headers[i]);
            }

            grid.AllowUserToAddRows = false;      // no empty row at the bottom
            grid.ReadOnly = true;                 // user can't type in the cells
            grid.RowHeadersVisible = false;       // hide the left gray column
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;   // each column fits its longest text
        }

        // Adds a clickable text link column (like "View", "Edit", "Archive")
        private void AddLinkColumn(DataGridView grid, string name, string text)
        {
            DataGridViewLinkColumn col = new DataGridViewLinkColumn();
            col.Name = name;
            col.HeaderText = text;
            col.Text = text;
            col.UseColumnTextForLinkValue = true;   // every cell shows the same text
            grid.Columns.Add(col);
        }

        // Makes the columns fit their text AND fill the whole table.
        //   Step 1: measure how wide each column must be to show its longest text.
        //   Step 2: use that width as the column's minimum width, so text is
        //           never cut off.
        //   Step 3: switch every column to "Fill" and give each one a weight equal
        //           to its width. The leftover space is then shared between ALL
        //           columns (long columns get a bigger share), so the table is
        //           always full from the left edge to the right edge.
        // Call it after the columns and rows have been added.
        private void FitColumns(DataGridView grid)
        {
            if (grid.Columns.Count == 0)
            {
                return;
            }

            // Step 1: measure (None first, so the grid doesn't resize by itself)
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            grid.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.AllCells);

            // Steps 2 and 3
            foreach (DataGridViewColumn col in grid.Columns)
            {
                int width = col.Width + 10;     // +10 = a little breathing room

                col.MinimumWidth = width;       // never narrower than its text
                col.FillWeight = width;         // bigger text = bigger share of extra space
                col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            }
        }

        // Finds one student row using the student number. Returns null if none.
        private string[] FindStudent(string studentNo)
        {
            foreach (string[] s in students)
            {
                if (s[S_NO] == studentNo)
                {
                    return s;
                }
            }
            return null;
        }

        // Archived students are hidden from counts and the dashboard
        private bool IsArchived(string[] student)
        {
            return student[S_STATUS] == "Archived";
        }

        // Turns "BS Information Technology" into "BSIT"
        private string GetProgramCode(string programName)
        {
            foreach (string[] p in programs)
            {
                if (p[1] == programName)
                {
                    return p[0];
                }
            }
            return "";
        }

        // Turns "BSIT" into "BS Information Technology"
        private string GetProgramName(string programCode)
        {
            foreach (string[] p in programs)
            {
                if (p[0] == programCode)
                {
                    return p[1];
                }
            }
            return "";
        }

        // Builds "Dela Cruz, Juan A." from the three name boxes
        private string BuildFullName(string last, string first, string middle)
        {
            string fullName = last + ", " + first;

            if (middle.Length > 0)
            {
                fullName = fullName + " " + char.ToUpper(middle[0]) + ".";
            }

            return fullName;
        }

        // Counts how many digits are inside a text (used to check phone numbers)
        private int CountDigits(string text)
        {
            int count = 0;
            foreach (char c in text)
            {
                if (char.IsDigit(c))
                {
                    count++;
                }
            }
            return count;
        }

        // =====================================================================
        //  PART 4: DASHBOARD SCREEN
        //  The 4 number cards + the "Recent enrollments" table.
        // =====================================================================
        private void LoadDashboardPage()
        {
            int studentCount = 0;    // students that are not archived
            int enrolledCount = 0;   // students that already have units enrolled

            foreach (string[] s in students)
            {
                if (IsArchived(s))
                {
                    continue;
                }

                studentCount++;

                if (Convert.ToInt32(s[S_UNITS]) > 0)
                {
                    enrolledCount++;
                }
            }

            // NOTE: numberofstudentsindashboard is assumed to be the "Students" number.
            numberofstudentsindashboard.Text = studentCount.ToString();
            numberofenrolledindashboard.Text = enrolledCount.ToString();
            numberofsubjectsofferedindashboard.Text = subjects.Count.ToString();
            numberofgradespendingindashboard.Text = "0";   // no grade data yet

            LoadRecentEnrollments();
        }

        // Fills the "Recent enrollments" table (also used by the search box)
        private void LoadRecentEnrollments()
        {
            SetupGrid(dgvStudents, new string[] { "Student no", "Name", "Program", "Units", "Status" });

            string search = SearchbynameorIDTB.Text.Trim().ToLower();

            // Go through the student numbers in enrollment order (newest first)
            foreach (string studentNo in recentEnrollNos)
            {
                string[] s = FindStudent(studentNo);

                // Skip if the student no longer exists
                if (s == null)
                {
                    continue;
                }

                // Hide archived students
                if (IsArchived(s))
                {
                    continue;
                }

                // Skip students that don't match the search text
                if (search != "" &&
                    !s[S_NAME].ToLower().Contains(search) &&
                    !s[S_NO].ToLower().Contains(search))
                {
                    continue;
                }

                dgvStudents.Rows.Add(s[S_NO], s[S_NAME], s[S_PROGRAM], s[S_UNITS], s[S_ENROLL]);

                // Only show the 10 most recent
                if (dgvStudents.Rows.Count >= 10)
                {
                    break;
                }
            }

            FitColumns(dgvStudents);
        }

        // Typing in the dashboard search box refreshes the table
        private void SearchbynameorIDTB_TextChanged(object sender, EventArgs e)
        {
            if (isLoading) return;
            LoadRecentEnrollments();
        }

        // "+ Add Student" button on the Dashboard: open an empty student form
        private void btnAddStudent_Click(object sender, EventArgs e)
        {
            OpenStudentForm("add", null);
        }

        // =====================================================================
        //  PART 5: STUDENTS SCREEN
        //  List of students with search, program filter, year filter and
        //  View / Edit / Archive links.
        // =====================================================================
        private void LoadStudentsGrid()
        {
            SetupGrid(Studentlistdgv, new string[] { "Student no.", "Name", "Program", "Year", "Status" });
            AddLinkColumn(Studentlistdgv, "colView", "View");
            AddLinkColumn(Studentlistdgv, "colEdit", "Edit");
            AddLinkColumn(Studentlistdgv, "colArchive", "Archive");

            // What the user typed / selected in the filters
            string search = studentSearchTB.Text.Trim().ToLower();
            string programFilter = Programfiltercb.Text;
            string yearFilter = yearlevelfiltercb.Text;

            foreach (string[] s in students)
            {
                // Search by name or student number
                if (search != "" &&
                    !s[S_NAME].ToLower().Contains(search) &&
                    !s[S_NO].ToLower().Contains(search))
                {
                    continue;
                }

                // Program filter
                if (programFilter != "All programs" && programFilter != "" && s[S_PROGRAM] != programFilter)
                {
                    continue;
                }

                // Year level filter
                if (yearFilter != "All year levels" && yearFilter != "" && s[S_YEAR] != yearFilter)
                {
                    continue;
                }

                Studentlistdgv.Rows.Add(s[S_NO], s[S_NAME], s[S_PROGRAM], s[S_YEAR], s[S_STATUS]);
            }

            FitColumns(Studentlistdgv);
        }

        // Search box, program filter and year filter all just reload the table
        private void studentSearchTB_TextChanged(object sender, EventArgs e)
        {
            if (isLoading) return;
            LoadStudentsGrid();
        }

        private void Programfiltercb_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (isLoading) return;
            LoadStudentsGrid();
        }

        private void yearlevelfiltercb_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (isLoading) return;
            LoadStudentsGrid();
        }

        // "Add Student" button in the Students screen: open an empty form
        private void AddStudentList_Click(object sender, EventArgs e)
        {
            OpenStudentForm("add", null);
        }

        // Runs when the user clicks View / Edit / Archive in the student table
        private void Studentlistdgv_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;   // user clicked the header row

            string columnName = Studentlistdgv.Columns[e.ColumnIndex].Name;
            string studentNo = Studentlistdgv.Rows[e.RowIndex].Cells[0].Value.ToString();
            string[] student = FindStudent(studentNo);

            if (student == null) return;

            if (columnName == "colView")
            {
                // Show the form filled in, but locked (can't type)
                OpenStudentForm("view", student);
            }
            else if (columnName == "colEdit")
            {
                // Archived students are locked
                if (IsArchived(student))
                {
                    MessageBox.Show("Archived students cannot be edited.", "Edit");
                    return;
                }

                // Show the form filled in and unlocked
                OpenStudentForm("edit", student);
            }
            else if (columnName == "colArchive")
            {
                DialogResult answer = MessageBox.Show("Archive " + student[S_NAME] + "?", "Archive",
                                                      MessageBoxButtons.YesNo);
                if (answer == DialogResult.Yes)
                {
                    student[S_STATUS] = "Archived";
                    RefreshStudentScreens();
                }
            }
        }

        // =====================================================================
        //  PART 6: STUDENT FORM (AddStudentDetailspanel)
        //  One form with three modes:
        //     add  = empty form, can type, Save adds a new student
        //     view = filled form, locked, no Save button
        //     edit = filled form, can type, Save updates the student
        // =====================================================================

        // Opens the form in the chosen mode. "student" is null in add mode.
        private void OpenStudentForm(string mode, string[] student)
        {
            formMode = mode;

            if (mode == "add")
            {
                ClearStudentForm();
                editingStudentNo = "";

                // Suggest the next student number: 2026-0005, 2026-0006, ...
                StudentIdTB.Text = "2026-" + (students.Count + 1).ToString("0000");

                StudentProfilelabelHeader.Text = "Add Student";
                SaveButton.Text = "Save Record";
                SaveButton.Visible = true;
                CancelButton.Text = "Cancel";
                SetFormEditable(true);
            }
            else
            {
                FillStudentForm(student);
                editingStudentNo = student[S_NO];

                if (mode == "view")
                {
                    StudentProfilelabelHeader.Text = "Student Profile";
                    SaveButton.Visible = false;       // nothing to save
                    CancelButton.Text = "Back";
                    SetFormEditable(false);
                }
                else   // edit
                {
                    StudentProfilelabelHeader.Text = "Edit Student";
                    SaveButton.Text = "Save Changes";
                    SaveButton.Visible = true;
                    CancelButton.Text = "Cancel";
                    SetFormEditable(true);

                    // The student number is the ID, so it can't be changed
                    StudentIdTB.ReadOnly = true;
                }
            }

            ShowPanel(AddStudentDetailspanel);
        }

        // Locks or unlocks all fields of the form
        private void SetFormEditable(bool editable)
        {
            // Text boxes use ReadOnly (the text stays dark and easy to read)
            Guna2TextBox[] boxes = { StudentIdTB, LastnameTB, FirstnameTB, middlenametb,
                                     AddressTB, ContactTB, GuardiannameTB, GuardianContactTB };
            foreach (Guna2TextBox box in boxes)
            {
                box.ReadOnly = !editable;
            }

            // Drop-downs and the date picker use Enabled
            BirthdateTP.Enabled = editable;
            SexCB.Enabled = editable;
            StatusCB.Enabled = editable;
            ProgramTB.Enabled = editable;
            YearCB.Enabled = editable;
        }

        // Empties every field
        private void ClearStudentForm()
        {
            StudentIdTB.Text = "";
            LastnameTB.Text = "";
            FirstnameTB.Text = "";
            middlenametb.Text = "";        // this is the Middle Name box
            AddressTB.Text = "";
            ContactTB.Text = "";
            GuardiannameTB.Text = "";
            GuardianContactTB.Text = "";

            BirthdateTP.Value = DateTime.Today;
            SexCB.SelectedIndex = -1;       // -1 = nothing selected
            StatusCB.SelectedIndex = -1;
            ProgramTB.SelectedIndex = -1;
            YearCB.SelectedIndex = -1;
        }

        // Copies a student's details into the form boxes
        private void FillStudentForm(string[] student)
        {
            StudentIdTB.Text = student[S_NO];
            LastnameTB.Text = student[S_LAST];
            FirstnameTB.Text = student[S_FIRST];
            middlenametb.Text = student[S_MIDDLE];
            AddressTB.Text = student[S_ADDRESS];
            ContactTB.Text = student[S_CONTACT];
            GuardiannameTB.Text = student[S_GUARDIAN];
            GuardianContactTB.Text = student[S_GUARDIANCONTACT];

            BirthdateTP.Value = Convert.ToDateTime(student[S_BIRTH]);
            SexCB.SelectedItem = student[S_SEX];
            StatusCB.SelectedItem = student[S_CIVIL];
            ProgramTB.SelectedItem = GetProgramName(student[S_PROGRAM]);
            YearCB.SelectedItem = student[S_YEAR];
        }

        // Checks the form. Returns "" if everything is fine,
        // otherwise returns the message to show the user.
        private string ValidateStudentForm()
        {
            if (StudentIdTB.Text.Trim() == "")
                return "Student ID is required.";

            // In add mode the student number must be new
            if (formMode == "add" && FindStudent(StudentIdTB.Text.Trim()) != null)
                return "That student ID already exists.";

            if (LastnameTB.Text.Trim() == "")
                return "Last name is required.";

            if (FirstnameTB.Text.Trim() == "")
                return "First name is required.";

            if (middlenametb.Text.Trim() == "")
                return "Middle name is required.";

            if (BirthdateTP.Value.Date > DateTime.Today)
                return "Birth date cannot be in the future.";

            if (SexCB.SelectedIndex < 0)
                return "Please choose the sex.";

            if (AddressTB.Text.Trim() == "")
                return "Address is required.";

            // Contact is optional, but if typed it needs at least 10 digits
            if (ContactTB.Text.Trim() != "" && CountDigits(ContactTB.Text) < 10)
                return "Contact number must have at least 10 digits.";

            if (GuardiannameTB.Text.Trim() == "")
                return "Guardian name is required.";

            if (CountDigits(GuardianContactTB.Text) < 10)
                return "Guardian contact must have at least 10 digits.";

            if (StatusCB.SelectedIndex < 0)
                return "Please choose the civil status.";

            if (ProgramTB.SelectedIndex < 0)
                return "Please choose a program.";

            if (YearCB.SelectedIndex < 0)
                return "Please choose a year level.";

            return "";   // no problems found
        }

        // Save button: adds a new student (add mode) or updates one (edit mode)
        private void SaveButton_Click(object sender, EventArgs e)
        {
            // 1. Check the form first
            string error = ValidateStudentForm();
            if (error != "")
            {
                MessageBox.Show(error, "Please check", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 2. Read the values from the boxes
            string last = LastnameTB.Text.Trim();
            string first = FirstnameTB.Text.Trim();
            string middle = middlenametb.Text.Trim();
            string fullName = BuildFullName(last, first, middle);
            string programCode = GetProgramCode(ProgramTB.Text);

            // 3. Save it
            if (formMode == "add")
            {
                string[] newStudent = new string[] {
                    StudentIdTB.Text.Trim(), fullName, programCode, YearCB.Text,
                    "Not enrolled", "0", "",
                    last, first, middle,
                    BirthdateTP.Value.ToString("yyyy-MM-dd"), SexCB.Text,
                    AddressTB.Text.Trim(), ContactTB.Text.Trim(),
                    GuardiannameTB.Text.Trim(), GuardianContactTB.Text.Trim(), StatusCB.Text };

                students.Add(newStudent);
                MessageBox.Show(fullName + " was added.", "Saved");
            }
            else if (formMode == "edit")
            {
                string[] student = FindStudent(editingStudentNo);
                if (student == null) return;

                student[S_NAME] = fullName;
                student[S_PROGRAM] = programCode;
                student[S_YEAR] = YearCB.Text;
                student[S_LAST] = last;
                student[S_FIRST] = first;
                student[S_MIDDLE] = middle;
                student[S_BIRTH] = BirthdateTP.Value.ToString("yyyy-MM-dd");
                student[S_SEX] = SexCB.Text;
                student[S_ADDRESS] = AddressTB.Text.Trim();
                student[S_CONTACT] = ContactTB.Text.Trim();
                student[S_GUARDIAN] = GuardiannameTB.Text.Trim();
                student[S_GUARDIANCONTACT] = GuardianContactTB.Text.Trim();
                student[S_CIVIL] = StatusCB.Text;

                MessageBox.Show("Changes to " + fullName + " were saved.", "Saved");
            }

            // 4. Update every screen that shows students, then go back
            RefreshStudentScreens();
            ShowPanel(Studentpanel);
        }

        // Cancel / Back button: leave the form without saving
        private void CancelButton_Click(object sender, EventArgs e)
        {
            ShowPanel(Studentpanel);
        }

        // Re-fills every screen that shows student data.
        // Call this after adding, editing or archiving a student.
        private void RefreshStudentScreens()
        {
            LoadStudentsGrid();           // Students screen
            LoadDashboardPage();          // Dashboard cards + recent enrollments
            LoadAcademicRecord(students[0]);   // Academic Records screen
            // The Enrollment search reads the students list directly,
            // so new students can already be found there.
        }

        // =====================================================================
        //  PART 7: PROGRAMS & SUBJECTS SCREEN
        // =====================================================================
        private void LoadProgramsGrid()
        {
            SetupGrid(Programsdgv, new string[] { "Code", "Name", "Status" });

            foreach (string[] p in programs)
            {
                Programsdgv.Rows.Add(p[0], p[1], p[2]);
            }

            FitColumns(Programsdgv);
        }

        private void LoadSubjectsGrid()
        {
            // The last column (Program) says which program the subject belongs to.
            // "ALL" means the subject is offered to every program.
            SetupGrid(Subjectsdgv, new string[] { "Code", "Title", "Units", "Year", "Sem", "Program" });

            foreach (string[] s in subjects)
            {
                Subjectsdgv.Rows.Add(s[0], s[1], s[2], s[3], s[4], s[5]);
            }

            FitColumns(Subjectsdgv);
        }

        // Call this after the subjects list changes (for example when a
        // subject is added or edited). The Enrollment screen's Available
        // Subjects table reads from the Subjects table, so it updates too.
        private void RefreshSubjectScreens()
        {
            LoadSubjectsGrid();          // Programs & Subjects screen
            LoadAvailableSubjects();     // Enrollment screen (reads Subjectsdgv)
            LoadDashboardPage();         // "Subjects offered" card
        }

        // Reads the text of one cell in a grid row. Returns "" if the cell is empty.
        private string CellText(DataGridViewRow row, int columnIndex)
        {
            object value = row.Cells[columnIndex].Value;

            if (value == null)
            {
                return "";
            }

            return value.ToString();
        }

        // =====================================================================
        //  PART 8: ENROLLMENT SCREEN
        //  Pick student + term on the left, tick subjects on the right.
        // =====================================================================

        // Fills the "Available subjects" table based on the selected
        // program, year level and semester.
        private void LoadAvailableSubjects()
        {
            // Create the columns by hand because the first one is a checkbox
            AvailableSubjectsDGV.Rows.Clear();
            AvailableSubjectsDGV.Columns.Clear();

            DataGridViewCheckBoxColumn addColumn = new DataGridViewCheckBoxColumn();
            addColumn.HeaderText = "Add";
            AvailableSubjectsDGV.Columns.Add(addColumn);
            AvailableSubjectsDGV.Columns.Add("colCode", "Code");
            AvailableSubjectsDGV.Columns.Add("colTitle", "Title");
            AvailableSubjectsDGV.Columns.Add("colUnits", "Units");

            AvailableSubjectsDGV.AllowUserToAddRows = false;
            AvailableSubjectsDGV.RowHeadersVisible = false;
            AvailableSubjectsDGV.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;

            // Only the checkbox column can be changed by the user
            AvailableSubjectsDGV.ReadOnly = false;
            AvailableSubjectsDGV.Columns[1].ReadOnly = true;
            AvailableSubjectsDGV.Columns[2].ReadOnly = true;
            AvailableSubjectsDGV.Columns[3].ReadOnly = true;

            // "1st Year" -> "1st"   and   "1st Semester" -> "1st"
            string program = StudenttermProgramCB.Text;
            string year = StudenttermYearlabelCB.Text.Replace(" Year", "");
            string sem = StudenttermSemesterCB.Text.Replace(" Semester", "");

            // The subjects come from the Subjects table on the
            // Programs & Subjects screen (Subjectsdgv), row by row.
            // Subjectsdgv columns: 0=Code 1=Title 2=Units 3=Year 4=Sem 5=Program
            foreach (DataGridViewRow row in Subjectsdgv.Rows)
            {
                if (row.IsNewRow)
                {
                    continue;
                }

                string subjectProgram = CellText(row, 5);
                bool sameProgram = (subjectProgram == "ALL" || subjectProgram == program);

                if (sameProgram && CellText(row, 3) == year && CellText(row, 4) == sem)
                {
                    // true = checkbox starts ticked
                    AvailableSubjectsDGV.Rows.Add(true, CellText(row, 0), CellText(row, 1), CellText(row, 2));
                }
            }

            FitColumns(AvailableSubjectsDGV);

            UpdateTotalUnits();
        }

        // Adds up the units of every ticked subject and shows the total
        private void UpdateTotalUnits()
        {
            AvailSubResultUnitlabel.Text = "Total Units: " + GetTickedUnits();
        }

        // Adds up the units of the subjects that have a tick in the checkbox
        private int GetTickedUnits()
        {
            int total = 0;

            foreach (DataGridViewRow row in AvailableSubjectsDGV.Rows)
            {
                object tickValue = row.Cells[0].Value;
                bool isTicked = (tickValue != null && (bool)tickValue);

                if (isTicked)
                {
                    total = total + Convert.ToInt32(row.Cells[3].Value);
                }
            }

            return total;
        }

        // Clicking a checkbox: save the tick, then recount the units
        private void AvailableSubjectsDGV_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == 0)
            {
                AvailableSubjectsDGV.CommitEdit(DataGridViewDataErrorContexts.Commit);
                UpdateTotalUnits();
            }
        }

        // The student box is for TYPING a name. Nothing happens while typing.
        // The name is checked when "Confirm Enrollment" is pressed.
        // (This empty event must stay because the Designer uses it.)
        private void txtEnrollSearch_TextChanged(object sender, EventArgs e) { }

        // Looks for the student whose name (or student number) was typed.
        //   - exact name or number  -> that student
        //   - part of a name that matches only ONE student -> that student
        //   - nothing / many matches -> returns null and puts the reason in "message"
        // ("out string message" lets this method give back a second value.)
        private string[] FindStudentByTypedName(string typedText, out string message)
        {
            message = "";
            string text = typedText.Trim().ToLower();

            string[] onlyMatch = null;
            int matchCount = 0;

            foreach (string[] s in students)
            {
                // Archived students cannot be enrolled
                if (IsArchived(s))
                {
                    continue;
                }

                // An exact name or student number wins right away
                if (s[S_NAME].ToLower() == text || s[S_NO].ToLower() == text)
                {
                    return s;
                }

                // Otherwise count the students whose name contains the text
                if (s[S_NAME].ToLower().Contains(text))
                {
                    matchCount++;
                    onlyMatch = s;
                }
            }

            if (matchCount == 1)
            {
                return onlyMatch;
            }

            if (matchCount == 0)
            {
                message = "No student found with that name.\nAdd the student first in the Students screen.";
            }
            else
            {
                message = "More than one student matches.\nPlease type the full name or the student number.";
            }

            return null;
        }

        // Changing any term combo box reloads the available subjects
        private void guna2ComboBox1_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (isLoading) return;
            LoadAvailableSubjects();
        }

        private void StudenttermSemesterCB_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (isLoading) return;
            LoadAvailableSubjects();
        }

        private void StudenttermProgramCB_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (isLoading) return;
            LoadAvailableSubjects();
        }

        private void StudenttermYearlabelCB_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (isLoading) return;
            LoadAvailableSubjects();
        }

        // "Confirm Enrollment" button.
        // Steps: check the typed student -> check the subjects -> save the
        // enrollment -> show the student in the Dashboard's Recent enrollments.
        private void AvailSubConfirmEnrollment_Click(object sender, EventArgs e)
        {
            // 1. A student name must be typed
            if (txtEnrollSearch.Text.Trim() == "")
            {
                MessageBox.Show("Please type the student's name first.", "Enrollment",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 2. Find that student
            string message;
            string[] student = FindStudentByTypedName(txtEnrollSearch.Text, out message);

            if (student == null)
            {
                MessageBox.Show(message, "Enrollment", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 3. A student can only be enrolled once per term
            if (Convert.ToInt32(student[S_UNITS]) > 0)
            {
                MessageBox.Show(student[S_NAME] + " is already enrolled this term.", "Enrollment",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // 4. The selected program and year level must match the student
            if (student[S_PROGRAM] != StudenttermProgramCB.Text ||
                student[S_YEAR] + " Year" != StudenttermYearlabelCB.Text)
            {
                MessageBox.Show(student[S_NAME] + " is " + student[S_PROGRAM] + " " + student[S_YEAR] +
                                " Year.\nPlease select the same program and year level.", "Enrollment",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 5. At least one subject must be ticked
            int totalUnits = GetTickedUnits();

            if (totalUnits == 0)
            {
                MessageBox.Show("Please tick at least one subject.", "Enrollment",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 6. Ask for a final confirmation
            DialogResult answer = MessageBox.Show(
                "Enroll " + student[S_NAME] + " in " + totalUnits + " units?",
                "Confirm Enrollment", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (answer != DialogResult.Yes)
            {
                return;
            }

            // 7. Save the enrollment on the student's record
            student[S_UNITS] = totalUnits.ToString();
            student[S_ENROLL] = "Confirmed";
            student[S_STATUS] = "Enrolled";

            // Put the student at the TOP of the recent enrollments list
            recentEnrollNos.Insert(0, student[S_NO]);

            // 8. Clear the box and update every screen
            txtEnrollSearch.Text = "";
            RefreshStudentScreens();

            MessageBox.Show(student[S_NAME] + " is now enrolled (" + totalUnits + " units).", "Enrolled");

            // 9. Go to the Dashboard so the new enrollment can be seen
            ShowPanel(DashboardPanel);
        }

        // =====================================================================
        //  PART 9: ACADEMIC RECORDS SCREEN
        //  Shows one student's grades and computes the GWA
        //  (General Weighted Average = sum of grade x units / total units).
        // =====================================================================
        private void LoadAcademicRecord(string[] student)
        {
            SetupGrid(acadrecdgv, new string[] { "Code", "Title", "Units", "Grade", "Remark" });

            double totalPoints = 0;   // sum of (grade x units)
            int totalUnits = 0;       // sum of units

            // Only Juan (2026-0001) has grades in this sample.
            // Every other student shows an empty record.
            if (student[S_NO] == "2026-0001")
            {
                for (int i = 0; i < recCodes.Length; i++)
                {
                    // A grade of 3.00 or better (lower number) is a pass
                    string remark = "Failed";
                    if (recGrades[i] <= 3.00)
                    {
                        remark = "Passed";
                    }

                    acadrecdgv.Rows.Add(recCodes[i], recTitles[i], recUnits[i], recGrades[i].ToString("0.00"), remark);

                    totalPoints = totalPoints + (recGrades[i] * recUnits[i]);
                    totalUnits = totalUnits + recUnits[i];
                }
            }

            FitColumns(acadrecdgv);

            double gwa = 0;
            if (totalUnits > 0)
            {
                gwa = totalPoints / totalUnits;
            }

            AcadRecStudnamelabel.Text = student[S_NAME];
            gwaresultlabe.Text = "GWA: " + gwa.ToString("0.00");
        }

        // Search box: show the first student that matches the name or number
        private void AcadRecSearchTB_TextChanged(object sender, EventArgs e)
        {
            if (isLoading) return;

            string search = AcadRecSearchTB.Text.Trim().ToLower();
            if (search == "") return;

            foreach (string[] s in students)
            {
                if (s[S_NAME].ToLower().Contains(search) || s[S_NO].ToLower().Contains(search))
                {
                    LoadAcademicRecord(s);
                    return;   // stop at the first match
                }
            }
        }

        private void AcadRecPrintButton_Click(object sender, EventArgs e)
        {
            MessageBox.Show("Printing academic record...", "Print");
        }

        private void AcadRecExportbuttom_Click(object sender, EventArgs e)
        {
            MessageBox.Show("Exporting academic record to PDF...", "Export PDF");
        }

        // =====================================================================
        //  PART 10: REPORTS SCREEN
        //  A list of reports, each with Preview / Print / CSV / PDF links.
        // =====================================================================
        private void LoadReportsGrid()
        {
            SetupGrid(Reportdgv, new string[] { "Report" });
            AddLinkColumn(Reportdgv, "colPreview", "Preview");
            AddLinkColumn(Reportdgv, "colPrint", "Print");
            AddLinkColumn(Reportdgv, "colCsv", "CSV");
            AddLinkColumn(Reportdgv, "colPdf", "PDF");

            Reportdgv.Rows.Add("Student list");
            Reportdgv.Rows.Add("Student profile");
            Reportdgv.Rows.Add("Enrollment list");
            Reportdgv.Rows.Add("Class list per subject");
            Reportdgv.Rows.Add("Grade report per subject");
            Reportdgv.Rows.Add("Student academic record");

            FitColumns(Reportdgv);
        }

        // Clicking a link shows which report + action was chosen
        private void Reportdgv_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex == 0) return;

            string reportName = Reportdgv.Rows[e.RowIndex].Cells[0].Value.ToString();
            string action = Reportdgv.Columns[e.ColumnIndex].HeaderText;

            MessageBox.Show(action + ": " + reportName, "Reports");
        }

        // =====================================================================
        //  PART 11: SIDE MENU (navigation)
        //  All screens are panels stacked on top of each other.
        //  Showing one means bringing it to the front.
        //  NOTE: the panel names below are assumed. If you get a red
        //  underline, rename them to match your Designer.
        // =====================================================================
        private void ShowPanel(Control panelToShow)
        {
            panelToShow.Visible = true;
            panelToShow.BringToFront();
        }

        private void DashboardBTN_Click(object sender, EventArgs e)
        {
            LoadDashboardPage();
            ShowPanel(DashboardPanel);
        }

        private void StudentsBTN_Click(object sender, EventArgs e)
        {
            LoadStudentsGrid();
            ShowPanel(Studentpanel);
        }

        private void ProgramsSubjectsBTN_Click(object sender, EventArgs e)
        {
            ShowPanel(ProgramsSubjectpanel);
        }

        private void EnrollmentBTN_Click(object sender, EventArgs e)
        {
            ShowPanel(Enrollmentpanel);
        }

        private void AcademicBTN_Click(object sender, EventArgs e)
        {
            ShowPanel(AcademicRecordspanel);
        }

        private void ReportBTN_Click(object sender, EventArgs e)
        {
            ShowPanel(Reportpanel);
        }

        private void LogoutBTN_Click(object sender, EventArgs e)
        {
            DialogResult answer = MessageBox.Show("Log out?", "Log Out", MessageBoxButtons.YesNo);
            if (answer == DialogResult.Yes)
            {
                this.Close();
            }
        }

        // =====================================================================
        //  PART 12: EMPTY EVENTS
        //  The Designer file is connected to these names, so they must stay
        //  here even though they do nothing. Deleting them causes errors.
        // =====================================================================
        private void guna2Panel2_Paint(object sender, PaintEventArgs e) { }
        private void guna2HtmlLabel12_Click(object sender, EventArgs e) { }
        private void dgvStudents_CellContentClick(object sender, DataGridViewCellEventArgs e) { }
        private void pnlStudentProfile_Paint(object sender, PaintEventArgs e) { }
        private void Studentpanel_Paint(object sender, PaintEventArgs e) { }
        private void guna2Panel1_Paint(object sender, PaintEventArgs e) { }
        private void SchoolYearlabel_Click(object sender, EventArgs e) { }
        private void SchoolYearlabel_Click_1(object sender, EventArgs e) { }
        private void acadrecdgv_CellContentClick(object sender, DataGridViewCellEventArgs e) { }
        private void guna2HtmlLabel5_Click(object sender, EventArgs e) { }
        private void numberofenrolledindashboard_Click(object sender, EventArgs e) { }
        private void numberofsubjectsofferedindashboard_Click(object sender, EventArgs e) { }
        private void numberofgradespendingindashboard_Click(object sender, EventArgs e) { }
        private void Programsdgv_CellContentClick(object sender, DataGridViewCellEventArgs e) { }
        private void Subjectsdgv_CellContentClick(object sender, DataGridViewCellEventArgs e) { }
        private void AvailSubResultUnitlabel_Click(object sender, EventArgs e) { }
        private void AcadRecStudnamelabel_Click(object sender, EventArgs e) { }
        private void gwaresultlabe_Click(object sender, EventArgs e) { }

        // Student form fields (the Designer needs these names)
        private void StudentIdTB_TextChanged(object sender, EventArgs e) { }
        private void LastnameTB_TextChanged(object sender, EventArgs e) { }
        private void FirstnameTB_TextChanged(object sender, EventArgs e) { }
        private void guna2TextBox2_TextChanged(object sender, EventArgs e) { }
        private void BirthdateTP_ValueChanged(object sender, EventArgs e) { }
        private void SexCB_SelectedIndexChanged(object sender, EventArgs e) { }
        private void AddressTB_TextChanged(object sender, EventArgs e) { }
        private void ContactTB_TextChanged(object sender, EventArgs e) { }
        private void GuardiannameTB_TextChanged(object sender, EventArgs e) { }
        private void GuardianContactTB_TextChanged(object sender, EventArgs e) { }
        private void StatusCB_SelectedIndexChanged(object sender, EventArgs e) { }
        private void ProgramTB_SelectedIndexChanged(object sender, EventArgs e) { }
        private void YearCB_SelectedIndexChanged(object sender, EventArgs e) { }
        private void AddStudentDetailspanel_Paint(object sender, PaintEventArgs e) { }

        private void APcodeTB_TextChanged(object sender, EventArgs e)
        {

        }

        private void APnameTB_TextChanged(object sender, EventArgs e)
        {

        }

        private void APstatusDB_SelectedIndexChanged(object sender, EventArgs e)
        {

        }

        private void APbtn_Click(object sender, EventArgs e)
        {

        }

        private void AScodeTB_TextChanged(object sender, EventArgs e)
        {

        }

        private void AStitleTB_TextChanged(object sender, EventArgs e)
        {

        }

        private void ASbtn_Click(object sender, EventArgs e)
        {

        }

        private void ASunits_ValueChanged(object sender, EventArgs e)
        {

        }

        private void ASyearlevelCB_SelectedIndexChanged(object sender, EventArgs e)
        {

        }

        private void ASprogramCB_SelectedIndexChanged(object sender, EventArgs e)
        {

        }

        private void ASsemesterCB_SelectedIndexChanged(object sender, EventArgs e)
        {

        }
    }
}