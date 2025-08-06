    using Microsoft.Data.SqlClient;
    using System;
    using System.Collections.Generic;
    using System.Configuration;
    using System.Data;
using WarehouseSystem.Models;

namespace WarehouseSystem.Data
{
    public class DatabaseHelper
    {
        private readonly string _connectionString;

        public DatabaseHelper()
        {
            // استخدم هنا اتصالك المناسب
            _connectionString = ConfigurationManager.ConnectionStrings["WarehouseDB"]?.ConnectionString
                 ?? @"Data Source=(LocalDB)\MSSQLLocalDB;AttachDbFilename=|DataDirectory|\WarehouseDB.mdf;Integrated Security=True;Connect Timeout=30";
        }

        private SqlParameter[] ConvertToSqlParameters(Dictionary<string, object> parameters)
        {
            var sqlParams = new List<SqlParameter>();
            foreach (var param in parameters)
            {
                sqlParams.Add(new SqlParameter(param.Key, param.Value ?? DBNull.Value));
            }
            return sqlParams.ToArray();
        }

        public DataTable ExecuteQuery(string query, Dictionary<string, object> parameters = null)
        {
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                using (var command = new SqlCommand(query, connection))
                {
                    if (parameters != null)
                        command.Parameters.AddRange(ConvertToSqlParameters(parameters));

                    using (var adapter = new SqlDataAdapter(command))
                    {
                        var dataTable = new DataTable();
                        adapter.Fill(dataTable);
                        return dataTable;
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في تنفيذ الاستعلام: {ex.Message}");
            }
        }

        public object ExecuteScalar(string query, Dictionary<string, object> parameters = null)
        {
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                using (var command = new SqlCommand(query, connection))
                {
                    connection.Open();
                    if (parameters != null)
                        command.Parameters.AddRange(ConvertToSqlParameters(parameters));

                    return command.ExecuteScalar();
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في تنفيذ الاستعلام: {ex.Message}");
            }
        }

        public int ExecuteNonQuery(string query, Dictionary<string, object> parameters = null)
        {
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                using (var command = new SqlCommand(query, connection))
                {
                    connection.Open();
                    if (parameters != null)
                        command.Parameters.AddRange(ConvertToSqlParameters(parameters));

                    return command.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في تنفيذ العملية: {ex.Message}");
            }
        }

        public Product GetProductByBarcode(string barcode)
        {
            string query = @"SELECT TOP 1 * FROM Products WHERE Barcode = @Barcode";

            var parameters = new Dictionary<string, object>
          {
              { "@Barcode", barcode }
          };

            var result = ExecuteQuery(query, parameters);
            if (result.Rows.Count == 0)
                return null;

            var row = result.Rows[0];

            return new Product
            {
                ProductId = Convert.ToInt32(row["ProductId"]),
                ProductName = row["ProductName"].ToString(),
                Barcode = row["Barcode"].ToString(),
                ReferencePrice = Convert.ToDecimal(row["ReferencePrice"])
                // أضف باقي الخصائص إذا في
            };
        }
    }
}
