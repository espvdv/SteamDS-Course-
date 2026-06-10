using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace SteamDiscountBot
{
    public class ActiveDiscount
    {
        public int AppId { get; set; }
        public string Name { get; set; } = "";
        public int DiscountPercent { get; set; }
        public decimal FinalPrice { get; set; }
        public decimal OriginalPrice { get; set; }
        public string Currency { get; set; } = "USD";
        public long DiscountExpiration { get; set; }
        public DateTime FirstSeen { get; set; }
        public DateTime LastNotified { get; set; }
    }

    public class DiscountDatabase
    {
        private string connectionString = "Data Source=discounts.db";

        public void CreateTables()
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS ActiveDiscounts (
                    AppId INTEGER PRIMARY KEY,
                    Name TEXT,
                    DiscountPercent INTEGER,
                    FinalPrice REAL,
                    OriginalPrice REAL,
                    Currency TEXT,
                    DiscountExpiration INTEGER,
                    FirstSeen TEXT,
                    LastNotified TEXT
                );
                
                CREATE TABLE IF NOT EXISTS DiscountHistory (
                    AppId INTEGER PRIMARY KEY,
                    Name TEXT,
                    MaxDiscountPercent INTEGER,
                    FirstSeen TEXT,
                    LastSeen TEXT,
                    TimesSeen INTEGER
                )";
            cmd.ExecuteNonQuery();
            Console.WriteLine("✅ База даних знижок готова");
        }

        public void AddOrUpdateDiscount(SteamGame game)
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();

            var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                INSERT OR REPLACE INTO ActiveDiscounts 
                (AppId, Name, DiscountPercent, FinalPrice, OriginalPrice, Currency, DiscountExpiration, FirstSeen, LastNotified)
                VALUES (@id, @name, @discount, @final, @orig, @curr, @exp, COALESCE((SELECT FirstSeen FROM ActiveDiscounts WHERE AppId = @id), @first), @last)";
            cmd.Parameters.AddWithValue("@id", game.AppId);
            cmd.Parameters.AddWithValue("@name", game.Name);
            cmd.Parameters.AddWithValue("@discount", game.DiscountPercent);
            cmd.Parameters.AddWithValue("@final", (double)game.FinalPrice);
            cmd.Parameters.AddWithValue("@orig", (double)game.OriginalPrice);
            cmd.Parameters.AddWithValue("@curr", game.Currency);
            cmd.Parameters.AddWithValue("@exp", game.DiscountExpiration);
            cmd.Parameters.AddWithValue("@first", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            cmd.Parameters.AddWithValue("@last", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            cmd.ExecuteNonQuery();

            UpdateDiscountHistory(game);
        }

        public void ForceUpdateDiscount(int appId, int newDiscount)
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE ActiveDiscounts SET DiscountPercent = @discount WHERE AppId = @id";
            cmd.Parameters.AddWithValue("@discount", newDiscount);
            cmd.Parameters.AddWithValue("@id", appId);
            cmd.ExecuteNonQuery();
            Console.WriteLine($"🔄 Примусово оновлено гру {appId} до {newDiscount}%");
        }

        private void UpdateDiscountHistory(SteamGame game)
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();

            var checkCmd = connection.CreateCommand();
            checkCmd.CommandText = "SELECT MaxDiscountPercent FROM DiscountHistory WHERE AppId = @id";
            checkCmd.Parameters.AddWithValue("@id", game.AppId);
            var existingMax = checkCmd.ExecuteScalar();

            if (existingMax == null)
            {
                var insertCmd = connection.CreateCommand();
                insertCmd.CommandText = @"
                    INSERT INTO DiscountHistory (AppId, Name, MaxDiscountPercent, FirstSeen, LastSeen, TimesSeen)
                    VALUES (@id, @name, @discount, @date, @date, 1)";
                insertCmd.Parameters.AddWithValue("@id", game.AppId);
                insertCmd.Parameters.AddWithValue("@name", game.Name);
                insertCmd.Parameters.AddWithValue("@discount", game.DiscountPercent);
                insertCmd.Parameters.AddWithValue("@date", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                insertCmd.ExecuteNonQuery();
                Console.WriteLine($"📊 Додано в історію: {game.Name} - {game.DiscountPercent}%");
            }
            else
            {
                int currentMax = Convert.ToInt32(existingMax);

                if (game.DiscountPercent > currentMax)
                {
                    var updateCmd = connection.CreateCommand();
                    updateCmd.CommandText = @"
                        UPDATE DiscountHistory 
                        SET MaxDiscountPercent = @newMax, 
                            Name = @name,
                            LastSeen = @date,
                            TimesSeen = TimesSeen + 1
                        WHERE AppId = @id";
                    updateCmd.Parameters.AddWithValue("@newMax", game.DiscountPercent);
                    updateCmd.Parameters.AddWithValue("@name", game.Name);
                    updateCmd.Parameters.AddWithValue("@date", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                    updateCmd.Parameters.AddWithValue("@id", game.AppId);
                    updateCmd.ExecuteNonQuery();
                    Console.WriteLine($"🏆 НОВИЙ РЕКОРД! {game.Name} - {game.DiscountPercent}% (було {currentMax}%)");
                }
                else
                {
                    var updateCmd = connection.CreateCommand();
                    updateCmd.CommandText = @"
                        UPDATE DiscountHistory 
                        SET LastSeen = @date,
                            TimesSeen = TimesSeen + 1
                        WHERE AppId = @id";
                    updateCmd.Parameters.AddWithValue("@date", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                    updateCmd.Parameters.AddWithValue("@id", game.AppId);
                    updateCmd.ExecuteNonQuery();
                }
            }
        }

        public void RemoveExpiredDiscounts()
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM ActiveDiscounts WHERE DiscountExpiration < @now";
            cmd.Parameters.AddWithValue("@now", now);
            int deleted = cmd.ExecuteNonQuery();
            if (deleted > 0) Console.WriteLine($"🗑 Видалено {deleted} прострочених знижок");
        }

        public List<ActiveDiscount> GetAllActiveDiscounts()
        {
            var discounts = new List<ActiveDiscount>();
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            RemoveExpiredDiscounts();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT * FROM ActiveDiscounts ORDER BY DiscountPercent DESC";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                discounts.Add(new ActiveDiscount
                {
                    AppId = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    DiscountPercent = reader.GetInt32(2),
                    FinalPrice = (decimal)reader.GetDouble(3),
                    OriginalPrice = (decimal)reader.GetDouble(4),
                    Currency = reader.GetString(5),
                    DiscountExpiration = reader.GetInt64(6),
                    FirstSeen = DateTime.Parse(reader.GetString(7)),
                    LastNotified = DateTime.Parse(reader.GetString(8))
                });
            }
            return discounts;
        }

        public List<ActiveDiscount> GetNewDiscountsSince(DateTime since)
        {
            var discounts = new List<ActiveDiscount>();
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT * FROM ActiveDiscounts WHERE FirstSeen >= @since ORDER BY FirstSeen DESC";
            cmd.Parameters.AddWithValue("@since", since.ToString("yyyy-MM-dd HH:mm:ss"));
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                discounts.Add(new ActiveDiscount
                {
                    AppId = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    DiscountPercent = reader.GetInt32(2),
                    FinalPrice = (decimal)reader.GetDouble(3),
                    OriginalPrice = (decimal)reader.GetDouble(4),
                    Currency = reader.GetString(5),
                    DiscountExpiration = reader.GetInt64(6),
                    FirstSeen = DateTime.Parse(reader.GetString(7)),
                    LastNotified = DateTime.Parse(reader.GetString(8))
                });
            }
            return discounts;
        }

        public bool IsDiscountExists(int appId)
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM ActiveDiscounts WHERE AppId = @id";
            cmd.Parameters.AddWithValue("@id", appId);
            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }

        public bool IsRecordDiscount(int appId, int currentDiscount)
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT MaxDiscountPercent FROM DiscountHistory WHERE AppId = @id";
            cmd.Parameters.AddWithValue("@id", appId);
            var result = cmd.ExecuteScalar();

            if (result == null)
            {
                return false;
            }

            int maxDiscount = Convert.ToInt32(result);
            return currentDiscount >= maxDiscount;
        }

        public int GetMaxDiscountFromHistory(int appId)
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT MaxDiscountPercent FROM DiscountHistory WHERE AppId = @id";
            cmd.Parameters.AddWithValue("@id", appId);
            var result = cmd.ExecuteScalar();
            return result != null ? Convert.ToInt32(result) : 0;
        }
    }
}