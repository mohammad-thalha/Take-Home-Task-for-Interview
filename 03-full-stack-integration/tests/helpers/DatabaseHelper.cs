using Npgsql;
using System;
using System.Data;

namespace EcommerceTests.Helpers
{
    public class DatabaseHelper
    {
        private readonly string _connectionString;
        private NpgsqlConnection _connection;

        public DatabaseHelper(string host, int port, string database, string username, string password)
        {
            _connectionString = $"Host={host};Port={port};Database={database};Username={username};Password={password};Timeout=10";
        }

        public void Connect()
        {
            if (_connection == null)
            {
                _connection = new NpgsqlConnection(_connectionString);
            }
            if (_connection.State != ConnectionState.Open)
            {
                _connection.Open();
            }
        }

        public void Disconnect()
        {
            if (_connection != null)
            {
                if (_connection.State == ConnectionState.Open)
                {
                    _connection.Close();
                }
                _connection.Dispose();
                _connection = null;
            }
        }

        public Order GetOrderById(string orderId)
        {
            Connect();
            const string query = "SELECT order_id, customer_email, original_amount, discount_amount, final_amount, promotion_code, status, created_at FROM orders WHERE order_id = @orderId";
            
            using var command = new NpgsqlCommand(query, _connection);
            command.Parameters.AddWithValue("orderId", orderId);
            
            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                return new Order
                {
                    OrderId = reader.GetString(0),
                    CustomerEmail = reader.GetString(1),
                    OriginalAmount = reader.GetDecimal(2),
                    DiscountAmount = reader.GetDecimal(3),
                    FinalAmount = reader.GetDecimal(4),
                    PromotionCode = reader.IsDBNull(5) ? null : reader.GetString(5),
                    Status = reader.GetString(6),
                    CreatedAt = reader.GetDateTime(7)
                };
            }
            return null;
        }

        public AuditLog GetAuditLogByOrderId(string orderId)
        {
            Connect();
            const string query = "SELECT audit_id, promotion_id, order_id, discount_applied, used_at FROM promotion_audit_log WHERE order_id = @orderId";
            
            using var command = new NpgsqlCommand(query, _connection);
            command.Parameters.AddWithValue("orderId", orderId);
            
            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                return new AuditLog
                {
                    AuditId = reader.GetInt32(0),
                    PromotionId = reader.GetString(1),
                    OrderId = reader.GetString(2),
                    DiscountApplied = reader.GetDecimal(3),
                    UsedAt = reader.GetDateTime(4)
                };
            }
            return null;
        }

        public void DeleteOrder(string orderId)
        {
            Connect();
            const string query = "DELETE FROM orders WHERE order_id = @orderId";
            
            using var command = new NpgsqlCommand(query, _connection);
            command.Parameters.AddWithValue("orderId", orderId);
            
            command.ExecuteNonQuery();
        }

        public bool VerifyOrderTotals(string orderId, decimal expectedOriginal,
            decimal expectedDiscount, decimal expectedFinal)
        {
            var order = GetOrderById(orderId);
            if (order == null)
            {
                return false;
            }

            return order.OriginalAmount == expectedOriginal &&
                   order.DiscountAmount == expectedDiscount &&
                   order.FinalAmount == expectedFinal;
        }
    }

    public class Order
    {
        public string OrderId { get; set; }
        public string CustomerEmail { get; set; }
        public decimal OriginalAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal FinalAmount { get; set; }
        public string PromotionCode { get; set; }
        public string Status { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class AuditLog
    {
        public int AuditId { get; set; }
        public string PromotionId { get; set; }
        public string OrderId { get; set; }
        public decimal DiscountApplied { get; set; }
        public DateTime UsedAt { get; set; }
    }
}
