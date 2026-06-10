using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace SteamDiscountBot
{
    public class UserSettings
    {
        public string Language { get; set; } = "en";
        public string Currency { get; set; } = "USD";
        public List<string> AdditionalCurrencies { get; set; } = new();
    }

    public class Database
    {
        private string connectionString = "Data Source=users.db";

        public void CreateTable()
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS Users (
                    ChatId INTEGER PRIMARY KEY,
                    Username TEXT,
                    FirstSeen TEXT,
                    Language TEXT DEFAULT 'en',
                    Currency TEXT DEFAULT 'USD'
                )";
            cmd.ExecuteNonQuery();
            Console.WriteLine("✅ База даних користувачів готова");
        }

        public void AddUser(long chatId, string username)
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();

            var check = connection.CreateCommand();
            check.CommandText = "SELECT COUNT(*) FROM Users WHERE ChatId = @id";
            check.Parameters.AddWithValue("@id", chatId);
            bool exists = Convert.ToInt32(check.ExecuteScalar()) > 0;

            if (!exists)
            {
                var cmd = connection.CreateCommand();
                cmd.CommandText = "INSERT INTO Users (ChatId, Username, FirstSeen, Language, Currency) VALUES (@id, @name, @date, 'en', 'USD')";
                cmd.Parameters.AddWithValue("@id", chatId);
                cmd.Parameters.AddWithValue("@name", username ?? "unknown");
                cmd.Parameters.AddWithValue("@date", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.ExecuteNonQuery();
                Console.WriteLine($"✅ Користувача {chatId} додано (мова: en, валюта: USD)");
            }
        }

        public void RemoveUser(long chatId)
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM Users WHERE ChatId = @id";
            cmd.Parameters.AddWithValue("@id", chatId);
            cmd.ExecuteNonQuery();
        }

        public List<long> GetAllUsers()
        {
            var users = new List<long>();
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT ChatId FROM Users";
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) users.Add(reader.GetInt64(0));
            return users;
        }

        public int GetUsersCount()
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Users";
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        public UserSettings GetUserSettings(long chatId)
        {
            var settings = new UserSettings();
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT Language, Currency FROM Users WHERE ChatId = @id";
            cmd.Parameters.AddWithValue("@id", chatId);
            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                settings.Language = reader.IsDBNull(0) ? "en" : reader.GetString(0);
                settings.Currency = reader.IsDBNull(1) ? "USD" : reader.GetString(1);
            }
            return settings;
        }

        public void SetLanguage(long chatId, string language)
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE Users SET Language = @lang WHERE ChatId = @id";
            cmd.Parameters.AddWithValue("@lang", language);
            cmd.Parameters.AddWithValue("@id", chatId);
            cmd.ExecuteNonQuery();
        }

        public void SetCurrency(long chatId, string currency)
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE Users SET Currency = @curr WHERE ChatId = @id";
            cmd.Parameters.AddWithValue("@curr", currency);
            cmd.Parameters.AddWithValue("@id", chatId);
            cmd.ExecuteNonQuery();
        }

        public bool IsUserExists(long chatId)
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Users WHERE ChatId = @id";
            cmd.Parameters.AddWithValue("@id", chatId);
            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }
    }
}