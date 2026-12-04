namespace Student_Information_and_AcademicRecords_System
{
    public static class Session
    {
        public static string Username;
        public static string Role;      // "Registrar", "Instructor" or "Student"

        public static void Clear() { Username = null; Role = null; }
    }
}