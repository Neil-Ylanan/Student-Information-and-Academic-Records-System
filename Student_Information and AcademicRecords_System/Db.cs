using Npgsql;

namespace Student_Information_and_AcademicRecords_System
{
    // The ONE place that knows how to reach the database.
    public static class Db
    {
        // Change YOUR_PASSWORD to the password you typed when you set up PostgreSQL
        // (the one for the "postgres" user). Everything else can stay the same.
        public const string ConnectionString =
            "Host=localhost;Port=5432;Database=siars_db;Username=postgres;Password=siars";

        // Opens a new connection. Always use it inside a "using" so it is closed again:
        //     using (NpgsqlConnection conn = Db.Open()) { ... }
        public static NpgsqlConnection Open()
        {
            NpgsqlConnection conn = new NpgsqlConnection(ConnectionString);
            conn.Open();
            return conn;
        }
    }
}