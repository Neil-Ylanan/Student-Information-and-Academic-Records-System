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
        //  [2]=Program code [3]=Year        [4]=Status (Enrolled / Pending / Drop)
        //  [5]=Units enrolled   [6]=Enrollment status
        //  [7]=Last name  [8]=First name  [9]=Middle name
        //  [10]=Birth date  [11]=Sex  [12]=Address  [13]=Contact
        //  [14]=Guardian name  [15]=Guardian contact  [16]=Civil status
        List<string[]> students = new List<string[]>();

        // Student numbers in the order they were enrolled. The newest
        // enrollment is at the top (index 0). The Dashboard's
        // "Recent enrollments" table reads this list.
        List<string> recentEnrollNos = new List<string>();

        // Which subjects each student is enrolled in.
        // Key = student number, value = the subject codes (example: "IT 101").
        // The Grades screen reads this to list the students of a subject.
        Dictionary<string, List<string>> enrolledSubjects = new Dictionary<string, List<string>>();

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

        // True while the Subjects table is being rebuilt, so the "table
        // changed" events don't run again for every single row.
        bool isReloadingSubjects = false;

        // True while the Students table is being rebuilt, so changing its
        // rows by code is not mistaken for the user changing a Status.
        bool isFillingStudents = false;

        // Same idea for the Programs table (its Status column can be edited too)
        bool isFillingPrograms = false;

        // The Available Subjects table shows the subjects of the Subjects table.
        //   true  = only the subjects that fit the selected program, year level
        //           and semester (normal enrollment)
        //   false = EVERY subject in the Subjects table, no filtering at all
        const bool FilterByTerm = true;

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

            // The Add Program and Add Subject forms stay hidden until
            // their button is pressed
            APpanel.Visible = false;
            ASpanel.Visible = false;

            // Tell the form to run Dashboard_Load when it opens
            this.Load += Dashboard_Load;

            // Run Dashboard_Shown after the form appears on screen
            this.Shown += Dashboard_Shown;

            // Connect the two tables: whenever a row is added, removed or edited
            // in the Subjects table (Subjectsdgv), the Available Subjects table
            // on the Enrollment screen updates by itself.
            Subjectsdgv.RowsAdded += Subjectsdgv_RowsAdded;
            Subjectsdgv.RowsRemoved += Subjectsdgv_RowsRemoved;
            Subjectsdgv.CellValueChanged += Subjectsdgv_CellValueChanged;

            // "Add Student" button inside the Students screen
            // NOTE: AddStudentList is the button name from the Designer.
            // If you get a red underline, rename it to your button's name.
            AddStudentList.Click += AddStudentList_Click;

            // "Add Program" and "Add Subject" buttons in the Programs & Subjects screen
            // NOTE: ProgramsAddButton and AddSubProgramSubButton are the button names
            // from the Designer. If you get a red underline, rename them.
            ProgramsAddButton.Click += ProgramsAddButton_Click;
            AddSubProgramSubButton.Click += AddSubProgramSubButton_Click;

            // Status drop-down in the Students table
            Studentlistdgv.CurrentCellDirtyStateChanged += Studentlistdgv_CurrentCellDirtyStateChanged;
            Studentlistdgv.CellValueChanged += Studentlistdgv_CellValueChanged;
            Studentlistdgv.DataError += Studentlistdgv_DataError;

            // Status drop-down in the Programs table (Active / Inactive)
            Programsdgv.CurrentCellDirtyStateChanged += Programsdgv_CurrentCellDirtyStateChanged;
            Programsdgv.CellValueChanged += Programsdgv_CellValueChanged;
            Programsdgv.DataError += Programsdgv_DataError;

            // Rows are only selected when the user clicks them.
            // The selection is removed again by clicking the empty part of a
            // table, or anywhere outside the tables.
            foreach (DataGridView grid in GetAllGrids())
            {
                grid.MouseDown += Grid_MouseDown;   // click on the empty part of the table
                grid.Leave += Grid_Leave;           // the table lost the focus
            }
            HookClearSelectionClicks(this);         // click on the form, panels, labels...
        }

        // Runs once when the form opens. It fills every screen with data.
        private void Dashboard_Load(object sender, EventArgs e)
        {
            isLoading = true;

            CreateSampleData();
            FillComboBoxes();

            LoadSubjectsGrid();          // first: the Dashboard, Enrollment and Grades read from it
            FillGradesCombo();           // Grades screen: subject list (from the Subjects table)
            LoadDashboardPage();
            LoadStudentsGrid();
            LoadProgramsGrid();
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
            FitColumns(gradesdgv);

            // These two forms must only appear when their button is pressed
            APpanel.Visible = false;
            ASpanel.Visible = false;

            // No row is selected until the user clicks one
            this.BeginInvoke(new MethodInvoker(ClearAllGridSelections));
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
                "2026-0004", "Garcia, Liza P.", "BSIT", "4th", "Pending", "0", "",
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

            // Two more subjects so the other programs have subjects too
            subjects.Add(new string[] { "CS 201", "Data Structures and Algorithms", "3", "2nd", "1st", "BSCS" });
            subjects.Add(new string[] { "BA 301", "Strategic Management", "3", "3rd", "1st", "BSBA" });

            // The subjects the enrolled students are taking
            enrolledSubjects.Add("2026-0001", new List<string> { "IT 101", "IT 102", "GE 101" });
            enrolledSubjects.Add("2026-0002", new List<string> { "CS 201", "GE 101" });
            enrolledSubjects.Add("2026-0003", new List<string> { "BA 301", "GE 101" });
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

            // ----- Add Program / Add Subject forms -----
            FillAddFormCombos();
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

        // Adds a clickable text link column (like "View", "Edit")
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

                // A drop-down column also needs room for its arrow
                if (col is DataGridViewComboBoxColumn)
                {
                    width = width + 30;
                }

                col.MinimumWidth = width;       // never narrower than its text
                col.FillWeight = width;         // bigger text = bigger share of extra space
                col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            }

            // No row is selected until the user clicks one
            ClearGridSelection(grid);
        }

        // ----- Row selection -----
        // A table normally selects its first row by itself. The methods below
        // keep every table unselected until the user clicks a row.

        // Removes the selection of one table
        private void ClearGridSelection(DataGridView grid)
        {
            grid.ClearSelection();
            grid.CurrentCell = null;
        }

        // All the tables of the form
        private DataGridView[] GetAllGrids()
        {
            return new DataGridView[] { dgvStudents, Studentlistdgv, Programsdgv, Subjectsdgv,
                                        AvailableSubjectsDGV, acadrecdgv, Reportdgv, gradesdgv };
        }

        // Removes the selection of every table
        private void ClearAllGridSelections()
        {
            foreach (DataGridView grid in GetAllGrids())
            {
                ClearGridSelection(grid);
            }
        }

        // Clicking the EMPTY part of a table (below the last row) removes its selection
        private void Grid_MouseDown(object sender, MouseEventArgs e)
        {
            DataGridView grid = (DataGridView)sender;
            DataGridView.HitTestInfo hit = grid.HitTest(e.X, e.Y);

            if (hit.Type == DataGridViewHitTestType.None)
            {
                ClearGridSelection(grid);
            }
        }

        // Clicking something else that takes the focus (a text box, a button,
        // a drop-down) removes the selection of the table
        private void Grid_Leave(object sender, EventArgs e)
        {
            ClearGridSelection((DataGridView)sender);
        }

        // Clicking the form, a panel or a label (outside the tables)
        private void ClickOutsideGrids(object sender, EventArgs e)
        {
            ClearAllGridSelections();
        }

        // Connects ClickOutsideGrids to every control of the form, except
        // the tables themselves.
        private void HookClearSelectionClicks(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                if (child is DataGridView)
                {
                    continue;   // clicks inside a table are handled by the table
                }

                child.Click += ClickOutsideGrids;
                HookClearSelectionClicks(child);   // also the controls inside it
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

        // A student whose status is "Drop" is hidden from the Dashboard
        private bool IsDropped(string[] student)
        {
            return student[S_STATUS] == "Drop";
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
            int studentCount = 0;    // all students
            int enrolledCount = 0;   // students with units who are NOT dropped

            foreach (string[] s in students)
            {
                studentCount++;

                if (!IsDropped(s) && Convert.ToInt32(s[S_UNITS]) > 0)
                {
                    enrolledCount++;
                }
            }

            // NOTE: numberofstudentsindashboard is assumed to be the "Students" number.
            numberofstudentsindashboard.Text = studentCount.ToString();
            numberofenrolledindashboard.Text = enrolledCount.ToString();
            numberofsubjectsofferedindashboard.Text = Subjectsdgv.Rows.Count.ToString();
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

                // A dropped student is NOT shown on the Dashboard
                if (IsDropped(s))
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
        //  View / Edit links.
        // =====================================================================
        private void LoadStudentsGrid()
        {
            isFillingStudents = true;   // pause the "status changed" event while the table is rebuilt

            SetupGrid(Studentlistdgv, new string[] { "Student no.", "Name", "Program", "Year" });
            AddStatusColumn();          // Status = drop-down (Enrolled / Pending / Drop)
            AddLinkColumn(Studentlistdgv, "colView", "View");
            AddLinkColumn(Studentlistdgv, "colEdit", "Edit");

            // The table is locked, except the Status column which can be changed
            Studentlistdgv.ReadOnly = false;
            Studentlistdgv.ThemeStyle.ReadOnly = false;   // Guna setting that can lock the whole table
            Studentlistdgv.EditMode = DataGridViewEditMode.EditOnEnter;   // one click opens the drop-down
            foreach (DataGridViewColumn col in Studentlistdgv.Columns)
            {
                col.ReadOnly = (col.Name != "colStatus");
            }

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

                // The drop-down only knows Enrolled / Pending / Drop
                string status = s[S_STATUS];
                if (status != "Enrolled" && status != "Pending" && status != "Drop")
                {
                    status = "Pending";
                }

                Studentlistdgv.Rows.Add(s[S_NO], s[S_NAME], s[S_PROGRAM], s[S_YEAR], status);
            }

            FitColumns(Studentlistdgv);

            isFillingStudents = false;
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

        // Creates the Status column as a drop-down list
        private void AddStatusColumn()
        {
            DataGridViewComboBoxColumn col = new DataGridViewComboBoxColumn();
            col.Name = "colStatus";
            col.HeaderText = "Status";
            col.Items.Add("Pending");
            col.Items.Add("Enrolled");
            col.Items.Add("Drop");
            col.FlatStyle = FlatStyle.Flat;
            col.DisplayStyleForCurrentCellOnly = true;   // arrow only on the clicked cell
            Studentlistdgv.Columns.Add(col);
        }

        // When a value is picked in the Status drop-down, save it right away
        // (without this the change only counts after leaving the cell)
        private void Studentlistdgv_CurrentCellDirtyStateChanged(object sender, EventArgs e)
        {
            if (Studentlistdgv.IsCurrentCellDirty)
            {
                Studentlistdgv.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        }

        // If a Status cell ever holds a value that is not in the drop-down,
        // do nothing instead of showing the error window
        private void Studentlistdgv_DataError(object sender, DataGridViewDataErrorEventArgs e)
        {
            e.ThrowException = false;
        }

        // Runs after the Status of a student was changed in the table
        private void Studentlistdgv_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (isLoading || isFillingStudents) return;
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (Studentlistdgv.Columns[e.ColumnIndex].Name != "colStatus") return;

            string studentNo = CellText(Studentlistdgv.Rows[e.RowIndex], 0);
            string newStatus = CellText(Studentlistdgv.Rows[e.RowIndex], e.ColumnIndex);

            string[] student = FindStudent(studentNo);
            if (student == null || newStatus == "") return;

            // Save the new status on the student's record
            student[S_STATUS] = newStatus;

            // Update the Dashboard: a student set to "Drop" disappears from
            // Recent enrollments (and the Enrolled card)
            LoadDashboardPage();
            LoadGradesGrid();   // a dropped student also leaves the Grades table
        }

        // Runs when the user clicks View / Edit in the student table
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
                // Show the form filled in and unlocked
                OpenStudentForm("edit", student);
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
                    "Pending", "0", "",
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
        // Call this after adding, editing or enrolling a student.
        private void RefreshStudentScreens()
        {
            LoadStudentsGrid();           // Students screen
            LoadDashboardPage();          // Dashboard cards + recent enrollments
            LoadAcademicRecord(students[0]);   // Academic Records screen
            LoadGradesGrid();                  // Grades screen
            // The Enrollment search reads the students list directly,
            // so new students can already be found there.
        }

        // =====================================================================
        //  PART 7: PROGRAMS & SUBJECTS SCREEN
        // =====================================================================
        private void LoadProgramsGrid()
        {
            isFillingPrograms = true;   // pause the "status changed" event while the table is rebuilt

            SetupGrid(Programsdgv, new string[] { "Code", "Name" });
            AddProgramStatusColumn();   // Status = drop-down (Active / Inactive)

            // The table is locked, except the Status column which can be changed
            Programsdgv.ReadOnly = false;
            Programsdgv.ThemeStyle.ReadOnly = false;   // Guna setting that can lock the whole table
            Programsdgv.EditMode = DataGridViewEditMode.EditOnEnter;   // one click opens the drop-down
            foreach (DataGridViewColumn col in Programsdgv.Columns)
            {
                col.ReadOnly = (col.Name != "colProgStatus");
            }

            foreach (string[] p in programs)
            {
                // The drop-down only knows Active / Inactive
                string status = p[2];
                if (status != "Active" && status != "Inactive")
                {
                    status = "Active";
                }

                Programsdgv.Rows.Add(p[0], p[1], status);
            }

            FitColumns(Programsdgv);

            isFillingPrograms = false;
        }

        // Creates the Status column of the Programs table as a drop-down list
        private void AddProgramStatusColumn()
        {
            DataGridViewComboBoxColumn col = new DataGridViewComboBoxColumn();
            col.Name = "colProgStatus";
            col.HeaderText = "Status";
            col.Items.Add("Active");
            col.Items.Add("Inactive");
            col.FlatStyle = FlatStyle.Flat;
            col.DisplayStyleForCurrentCellOnly = true;   // arrow only on the clicked cell
            Programsdgv.Columns.Add(col);
        }

        // When a value is picked in the Status drop-down, save it right away
        private void Programsdgv_CurrentCellDirtyStateChanged(object sender, EventArgs e)
        {
            if (Programsdgv.IsCurrentCellDirty)
            {
                Programsdgv.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        }

        // Runs after the Status of a program was changed in the table
        private void Programsdgv_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (isLoading || isFillingPrograms) return;
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (Programsdgv.Columns[e.ColumnIndex].Name != "colProgStatus") return;

            string code = CellText(Programsdgv.Rows[e.RowIndex], 0);
            string newStatus = CellText(Programsdgv.Rows[e.RowIndex], e.ColumnIndex);

            string[] program = FindProgramByCode(code);
            if (program == null || newStatus == "") return;

            // Save the new status on the program's record
            program[2] = newStatus;
        }

        // Do nothing (instead of showing the error window) if a Status cell
        // ever holds a value that is not in the drop-down
        private void Programsdgv_DataError(object sender, DataGridViewDataErrorEventArgs e)
        {
            e.ThrowException = false;
        }

        private void LoadSubjectsGrid()
        {
            isReloadingSubjects = true;   // pause the "table changed" events

            // The last column (Program) says which program the subject belongs to.
            // "ALL" means the subject is offered to every program.
            SetupGrid(Subjectsdgv, new string[] { "Code", "Title", "Units", "Year", "Sem", "Program" });

            foreach (string[] s in subjects)
            {
                Subjectsdgv.Rows.Add(s[0], s[1], s[2], s[3], s[4], s[5]);
            }

            FitColumns(Subjectsdgv);

            isReloadingSubjects = false;
        }

        // Call this after the subjects list changes (for example when a
        // subject is added or edited). The Enrollment screen's Available
        // Subjects table reads from the Subjects table, so it updates too.
        private void RefreshSubjectScreens()
        {
            LoadSubjectsGrid();          // Programs & Subjects screen
            LoadAvailableSubjects();     // Enrollment screen (reads Subjectsdgv)
            FillGradesCombo();           // Grades screen (subject list)
            LoadDashboardPage();         // "Subjects offered" card
        }

        // These three events run when the Subjects table changes. They all do
        // the same thing: update the Available Subjects table.
        private void Subjectsdgv_RowsAdded(object sender, DataGridViewRowsAddedEventArgs e)
        {
            SyncAvailableSubjects();
        }

        private void Subjectsdgv_RowsRemoved(object sender, DataGridViewRowsRemovedEventArgs e)
        {
            SyncAvailableSubjects();
        }

        private void Subjectsdgv_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            SyncAvailableSubjects();
        }

        // Updates everything that depends on the Subjects table
        private void SyncAvailableSubjects()
        {
            // Ignore changes made while the form or the table is still being built
            if (isLoading || isReloadingSubjects)
            {
                return;
            }

            LoadAvailableSubjects();
            FillGradesCombo();
            numberofsubjectsofferedindashboard.Text = Subjectsdgv.Rows.Count.ToString();
        }

        // Makes year/semester text comparable:
        //   "1st Year", "1st Semester", " 1ST ", "1"  ->  "1st"
        private string NormalizeLevel(string text)
        {
            string result = text.Trim().ToLower();
            result = result.Replace(" year", "").Replace(" semester", "").Replace(" sem", "");
            result = result.Trim();

            if (result == "1") return "1st";
            if (result == "2") return "2nd";
            if (result == "3") return "3rd";
            if (result == "4") return "4th";

            return result;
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
        //  PART 7B: ADD PROGRAM AND ADD SUBJECT
        //  "Add Program" opens APpanel. Saving adds a row to the Programs table
        //  AND makes the new program appear in every program drop-down
        //  (including the Program box of the Add Subject form, ASpanel).
        //  "Add Subject" opens ASpanel. Saving adds a row to the Subjects table,
        //  which also makes it available on the Enrollment screen.
        // =====================================================================

        // Fills the drop-downs of the Add Program / Add Subject forms
        private void FillAddFormCombos()
        {
            // Add Program: status
            APstatusDB.Items.Clear();
            APstatusDB.Items.Add("Active");
            APstatusDB.Items.Add("Inactive");
            APstatusDB.SelectedIndex = 0;

            // Add Subject: year level
            ASyearlevelCB.Items.Clear();
            ASyearlevelCB.Items.Add("1st Year");
            ASyearlevelCB.Items.Add("2nd Year");
            ASyearlevelCB.Items.Add("3rd Year");
            ASyearlevelCB.Items.Add("4th Year");
            ASyearlevelCB.SelectedIndex = 0;

            // Add Subject: semester
            ASsemesterCB.Items.Clear();
            ASsemesterCB.Items.Add("1st Semester");
            ASsemesterCB.Items.Add("2nd Semester");
            ASsemesterCB.SelectedIndex = 0;

            // Add Subject: program
            FillSubjectProgramCombo();
        }

        // Add Subject: program drop-down = "ALL" + every program in the Programs table
        private void FillSubjectProgramCombo()
        {
            string oldChoice = ASprogramCB.Text;   // remember what was selected

            ASprogramCB.Items.Clear();
            ASprogramCB.Items.Add("ALL");          // ALL = the subject is for every program
            foreach (string[] p in programs)
            {
                ASprogramCB.Items.Add(p[0]);
            }

            if (oldChoice != "" && ASprogramCB.Items.Contains(oldChoice))
            {
                ASprogramCB.SelectedItem = oldChoice;
            }
            else
            {
                ASprogramCB.SelectedIndex = -1;    // nothing selected
            }
        }

        // Refills every drop-down that lists programs. Called after a new
        // program is added so it shows up everywhere. The current selections
        // are kept.
        private void RefillProgramLists()
        {
            bool wasLoading = isLoading;
            isLoading = true;   // pause the combo box events while we refill

            // Remember what is selected now
            string filterOld = Programfiltercb.Text;
            string termOld = StudenttermProgramCB.Text;
            string formOld = ProgramTB.Text;

            // Students screen: program filter
            Programfiltercb.Items.Clear();
            Programfiltercb.Items.Add("All programs");
            foreach (string[] p in programs)
            {
                Programfiltercb.Items.Add(p[0]);
            }
            if (Programfiltercb.Items.Contains(filterOld)) Programfiltercb.SelectedItem = filterOld;
            else Programfiltercb.SelectedIndex = 0;

            // Enrollment screen: program
            StudenttermProgramCB.Items.Clear();
            foreach (string[] p in programs)
            {
                StudenttermProgramCB.Items.Add(p[0]);
            }
            if (StudenttermProgramCB.Items.Contains(termOld)) StudenttermProgramCB.SelectedItem = termOld;
            else StudenttermProgramCB.SelectedIndex = 0;

            // Student form: program name
            ProgramTB.Items.Clear();
            foreach (string[] p in programs)
            {
                ProgramTB.Items.Add(p[1]);
            }
            if (ProgramTB.Items.Contains(formOld)) ProgramTB.SelectedItem = formOld;
            else ProgramTB.SelectedIndex = -1;

            // Add Subject form: program
            FillSubjectProgramCombo();

            isLoading = wasLoading;

            LoadAvailableSubjects();
        }

        // Finds a program row by its code (not case sensitive). Returns null if none.
        private string[] FindProgramByCode(string code)
        {
            foreach (string[] p in programs)
            {
                if (p[0].ToUpper() == code.ToUpper())
                {
                    return p;
                }
            }
            return null;
        }

        // Finds a subject row by its code (not case sensitive). Returns null if none.
        private string[] FindSubjectByCode(string code)
        {
            foreach (string[] s in subjects)
            {
                if (s[0].ToUpper() == code.ToUpper())
                {
                    return s;
                }
            }
            return null;
        }

        // ----- ADD PROGRAM -----

        // "Add Program" button (Programs & Subjects screen): open the empty form
        private void ProgramsAddButton_Click(object sender, EventArgs e)
        {
            APcodeTB.Text = "";
            APnameTB.Text = "";
            APstatusDB.SelectedIndex = 0;   // Active

            ShowPanel(APpanel);
        }

        // Save button of the Add Program form
        private void APbtn_Click(object sender, EventArgs e)
        {
            string code = APcodeTB.Text.Trim().ToUpper();   // BSIT, BSCS ...
            string name = APnameTB.Text.Trim();

            // 1. Check the form
            string error = "";

            if (code == "")
                error = "Program code is required.";
            else if (code.Contains(" "))
                error = "Program code cannot contain spaces (example: BSIT).";
            else if (FindProgramByCode(code) != null)
                error = "A program with the code " + code + " already exists.";
            else if (name == "")
                error = "Program name is required.";
            else if (APstatusDB.SelectedIndex < 0)
                error = "Please choose the status.";

            // The name must also be new
            if (error == "")
            {
                foreach (string[] p in programs)
                {
                    if (p[1].ToLower() == name.ToLower())
                    {
                        error = "A program named \"" + p[1] + "\" already exists.";
                    }
                }
            }

            if (error != "")
            {
                MessageBox.Show(error, "Please check", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 2. Save it
            programs.Add(new string[] { code, name, APstatusDB.Text });

            // 3. Show it everywhere: Programs table + all program drop-downs
            LoadProgramsGrid();
            RefillProgramLists();

            MessageBox.Show(code + " was added.", "Saved");

            // 4. Go back to the Programs & Subjects screen
            ShowPanel(ProgramsSubjectpanel);
        }

        // ----- ADD SUBJECT -----

        // "Add Subject" button (Programs & Subjects screen): open the empty form
        private void AddSubProgramSubButton_Click(object sender, EventArgs e)
        {
            AScodeTB.Text = "";
            AStitleTB.Text = "";
            ASunits.Value = 3;                 // most subjects are 3 units
            ASyearlevelCB.SelectedIndex = 0;   // 1st Year
            ASsemesterCB.SelectedIndex = 0;    // 1st Semester
            ASprogramCB.SelectedIndex = -1;    // the user must choose

            // Make sure the program list is up to date
            FillSubjectProgramCombo();

            ShowPanel(ASpanel);
        }

        // Save button of the Add Subject form
        private void ASbtn_Click(object sender, EventArgs e)
        {
            string code = AScodeTB.Text.Trim().ToUpper();   // IT 103
            string title = AStitleTB.Text.Trim();
            int units = Convert.ToInt32(ASunits.Value);

            // 1. Check the form
            string error = "";

            if (code == "")
                error = "Subject code is required.";
            else if (FindSubjectByCode(code) != null)
                error = "A subject with the code " + code + " already exists.";
            else if (title == "")
                error = "Subject title is required.";
            else if (units < 1 || units > 9)
                error = "Units must be from 1 to 9.";
            else if (ASprogramCB.SelectedIndex < 0)
                error = "Please choose the program (or ALL).";
            else if (ASyearlevelCB.SelectedIndex < 0)
                error = "Please choose the year level.";
            else if (ASsemesterCB.SelectedIndex < 0)
                error = "Please choose the semester.";

            if (error != "")
            {
                MessageBox.Show(error, "Please check", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 2. Save it. "1st Year" is stored as "1st", "1st Semester" as "1st"
            //    (the same way as the other subjects).
            string year = ASyearlevelCB.Text.Replace(" Year", "");
            string sem = ASsemesterCB.Text.Replace(" Semester", "");

            subjects.Add(new string[] { code, title, units.ToString(), year, sem, ASprogramCB.Text });

            // 3. Show it in the Subjects table and in Enrollment's Available Subjects
            RefreshSubjectScreens();

            MessageBox.Show(code + " was added.", "Saved");

            // 4. Go back to the Programs & Subjects screen
            ShowPanel(ProgramsSubjectpanel);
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

                // Program: blank or "ALL" fits every program. The Program column
                // may hold the code (BSIT) or the full name.
                string subjectProgram = CellText(row, 5).Trim().ToLower();
                bool sameProgram = (subjectProgram == "" || subjectProgram == "all" ||
                                    subjectProgram == program.ToLower() ||
                                    subjectProgram == GetProgramName(program).ToLower());

                // Year level and semester: blank fits every term
                string subjectYear = NormalizeLevel(CellText(row, 3));
                string subjectSem = NormalizeLevel(CellText(row, 4));
                bool sameYear = (subjectYear == "" || subjectYear == NormalizeLevel(year));
                bool sameSem = (subjectSem == "" || subjectSem == NormalizeLevel(sem));

                // FilterByTerm = false shows every subject of the Subjects table
                if (!FilterByTerm || (sameProgram && sameYear && sameSem))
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

                int units;
                if (isTicked && int.TryParse(Convert.ToString(row.Cells[3].Value), out units))
                {
                    total = total + units;
                }
            }

            return total;
        }

        // Returns the codes of the subjects that have a tick in the checkbox
        private List<string> GetTickedSubjectCodes()
        {
            List<string> codes = new List<string>();

            foreach (DataGridViewRow row in AvailableSubjectsDGV.Rows)
            {
                object tickValue = row.Cells[0].Value;
                bool isTicked = (tickValue != null && (bool)tickValue);

                if (isTicked)
                {
                    codes.Add(CellText(row, 1));   // column 1 = Code
                }
            }

            return codes;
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

            // 3a. A dropped student must be changed back first
            if (IsDropped(student))
            {
                MessageBox.Show(student[S_NAME] + " is dropped.\nChange the status in the Students screen first.",
                                "Enrollment", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 3b. A student can only be enrolled once per term
            if (student[S_STATUS] == "Enrolled" && Convert.ToInt32(student[S_UNITS]) > 0)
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
            recentEnrollNos.Remove(student[S_NO]);      // no double entries
            recentEnrollNos.Insert(0, student[S_NO]);

            // Remember WHICH subjects were ticked (the Grades screen uses this)
            enrolledSubjects[student[S_NO]] = GetTickedSubjectCodes();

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
        //  PART 9B: GRADES SCREEN
        //  The drop-down lists the subjects of the Programs & Subjects screen.
        //  Choosing a subject shows the students enrolled in it.
        // =====================================================================

        // Fills the subject drop-down from the Subjects table (Subjectsdgv).
        // Each item looks like:  IT 101 - Introduction to Computing
        private void FillGradesCombo()
        {
            bool wasLoading = isLoading;
            isLoading = true;   // pause the combo box event while we refill

            string oldChoice = GassignsubjectCB.Text;   // remember the current choice

            GassignsubjectCB.Items.Clear();
            foreach (DataGridViewRow row in Subjectsdgv.Rows)
            {
                if (row.IsNewRow)
                {
                    continue;
                }

                GassignsubjectCB.Items.Add(CellText(row, 0) + " - " + CellText(row, 1));
            }

            if (oldChoice != "" && GassignsubjectCB.Items.Contains(oldChoice))
            {
                GassignsubjectCB.SelectedItem = oldChoice;
            }
            else
            {
                GassignsubjectCB.SelectedIndex = -1;    // nothing chosen yet
            }

            isLoading = wasLoading;

            LoadGradesGrid();
        }

        // Shows the students enrolled in the chosen subject
        private void LoadGradesGrid()
        {
            SetupGrid(gradesdgv, new string[] { "Student no.", "Name", "Program", "Year", "Grade", "Remark" });

            string chosen = GassignsubjectCB.Text;

            if (chosen != "")
            {
                // "IT 101 - Introduction to Computing"  ->  "IT 101"
                string subjectCode = chosen.Split(new string[] { " - " }, StringSplitOptions.None)[0].Trim();

                foreach (string[] s in students)
                {
                    // A dropped student is not listed
                    if (IsDropped(s))
                    {
                        continue;
                    }

                    // Skip students that are not enrolled in this subject
                    if (!enrolledSubjects.ContainsKey(s[S_NO]) ||
                        !enrolledSubjects[s[S_NO]].Contains(subjectCode))
                    {
                        continue;
                    }

                    // Grade and remark (only Juan has grades in this sample)
                    string grade = "";
                    string remark = "";

                    if (s[S_NO] == "2026-0001")
                    {
                        for (int i = 0; i < recCodes.Length; i++)
                        {
                            if (recCodes[i] == subjectCode)
                            {
                                grade = recGrades[i].ToString("0.00");

                                if (recGrades[i] <= 3.00)
                                {
                                    remark = "Passed";
                                }
                                else
                                {
                                    remark = "Failed";
                                }
                            }
                        }
                    }

                    gradesdgv.Rows.Add(s[S_NO], s[S_NAME], s[S_PROGRAM], s[S_YEAR], grade, remark);
                }
            }

            FitColumns(gradesdgv);
        }

        // Choosing a subject in the drop-down shows its students
        private void GassignsubjectCB_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (isLoading) return;
            LoadGradesGrid();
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
            // APpanel and ASpanel only appear when they are asked for.
            // Showing any other screen hides them.
            if (panelToShow != APpanel)
            {
                APpanel.Visible = false;
            }

            if (panelToShow != ASpanel)
            {
                ASpanel.Visible = false;
            }

            panelToShow.Visible = true;
            panelToShow.BringToFront();

            // The tables of the screen that just opened start with no row selected
            this.BeginInvoke(new MethodInvoker(ClearAllGridSelections));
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

        // Add Program / Add Subject form fields (the Designer needs these names)
        private void APcodeTB_TextChanged(object sender, EventArgs e) { }
        private void APnameTB_TextChanged(object sender, EventArgs e) { }
        private void APstatusDB_SelectedIndexChanged(object sender, EventArgs e) { }
        private void AScodeTB_TextChanged(object sender, EventArgs e) { }
        private void AStitleTB_TextChanged(object sender, EventArgs e) { }
        private void ASunits_ValueChanged(object sender, EventArgs e) { }
        private void ASyearlevelCB_SelectedIndexChanged(object sender, EventArgs e) { }
        private void ASprogramCB_SelectedIndexChanged(object sender, EventArgs e) { }
        private void ASsemesterCB_SelectedIndexChanged(object sender, EventArgs e) { }

        // Grades screen (not built yet - the Designer needs these names)
        private void gradesdgv_CellContentClick(object sender, DataGridViewCellEventArgs e) { }

        // Grades buttons: show the Grades screen
        // NOTE: Gradespanel is assumed to be the panel's name in the Designer.
        private void gradebtn_Click(object sender, EventArgs e)
        {
            LoadGradesGrid();
            ShowPanel(Gradespanel);
        }
        private void GradesBTN_Click(object sender, EventArgs e)
        {
            LoadGradesGrid();
            ShowPanel(Gradespanel);
        }

        // Visual Studio made a second copy of this event (the "_1" one) when the
        // label was double-clicked again. Only one of the two is used by the Designer.
        // Both are empty, so it is safe to keep both.
        private void AvailSubResultUnitlabel_Click_1(object sender, EventArgs e) { }
    }
}