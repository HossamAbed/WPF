using System;
using System.Collections.Generic;
using System.Data;
using WarehouseSystem.Data;
using WarehouseSystem.Models;

namespace WpfApp1.Service
{
    class CustomerService
    {
        private readonly DatabaseHelper dbHelper;
        private readonly List<Customer> allCustomers;

        public CustomerService()
        {
            dbHelper = new DatabaseHelper();
            allCustomers = new List<Customer>();
        }

        public List<Customer> GetAllCustomers()
        {
            try
            {

                string query = @"
                    SELECT CustomerId, CustomerName, Phone, Address, CreatedDate
                    FROM Customers
                    ORDER BY CustomerName";

                DataTable dt = dbHelper.ExecuteQuery(query);

                return ConvertDataTableToCustomers(dt);

             
            }
            catch (Exception ex)
            {
                // تسجيل الخطأ أو إعادته للسيرفيس
                throw new Exception($"خطأ في البحث عن العملاء: {ex.Message}");
                // إرجاع قائمة فاضية بدل null
            }
        }

        public List<Customer> SearchCustomers(string searchText)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(searchText))
                    return GetAllCustomers();

                string query = @"
                    SELECT CustomerId, CustomerName, Phone, Address, Email, CreatedDate
                    FROM Customers 
                    WHERE CustomerName LIKE @SearchText 
                       OR Phone LIKE @SearchText
                       OR CAST(CustomerId AS NVARCHAR) LIKE @SearchText
                    ORDER BY CustomerName";

                var parameters = new Dictionary<string, object>
                {
                    { "@SearchText", $"%{searchText}%" }
                };

                var dt = dbHelper.ExecuteQuery(query, parameters);
                return ConvertDataTableToCustomers(dt);
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في البحث عن العملاء: {ex.Message}");
            }
        }

        /// <summary>
        /// الحصول على عميل بالمعرف
        /// </summary>
        public Customer GetCustomerById(int customerId)
        {
            try
            {
                string query = @"
                    SELECT CustomerId, CustomerName, Phone, Address, Email, CreatedDate
                    FROM Customers 
                    WHERE CustomerId = @CustomerId";

                var parameters = new Dictionary<string, object>
                {
                    { "@CustomerId", customerId }
                };

                var dt = dbHelper.ExecuteQuery(query, parameters);
                var customers = ConvertDataTableToCustomers(dt);
                return customers.FirstOrDefault();
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في الحصول على العميل: {ex.Message}");
            }
        }

        /// <summary>
        /// إضافة عميل جديد
        /// </summary>
        public int AddCustomer(Customer customer)
        {
            try
            {
                string query = @"
                    INSERT INTO Customers (CustomerName, Phone, Address, Email)
                    OUTPUT INSERTED.CustomerId
                    VALUES (@CustomerName, @Phone, @Address, @Email)";

                var parameters = new Dictionary<string, object>
                {
                    { "@CustomerName", customer.CustomerName },
                    { "@Phone", customer.Phone ?? string.Empty },
                    { "@Address", customer.Address ?? string.Empty },
                };

                return Convert.ToInt32(dbHelper.ExecuteScalar(query, parameters));
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في إضافة العميل: {ex.Message}");
            }
        }

        /// <summary>
        /// تحديث عميل موجود
        /// </summary>
        public void UpdateCustomer(Customer customer)
        {
            try
            {
                string query = @"
                    UPDATE Customers 
                    SET CustomerName = @CustomerName,
                        Phone = @Phone,
                        Address = @Address,
                        Email = @Email
                    WHERE CustomerId = @CustomerId";

                var parameters = new Dictionary<string, object>
                {
                    { "@CustomerId", customer.CustomerId },
                    { "@CustomerName", customer.CustomerName },
                    { "@Phone", customer.Phone ?? string.Empty },
                    { "@Address", customer.Address ?? string.Empty }

                };

                dbHelper.ExecuteNonQuery(query, parameters);
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في تحديث العميل: {ex.Message}");
            }
        }

        /// <summary>
        /// حذف عميل
        /// </summary>
        public bool DeleteCustomer(int customerId)
        {
            try
            {
                // التحقق من عدم وجود فواتير للعميل
                if (HasSalesInvoices(customerId))
                {
                    throw new Exception("لا يمكن حذف العميل لوجود فواتير مرتبطة به");
                }

                string query = "DELETE FROM Customers WHERE CustomerId = @CustomerId";
                var parameters = new Dictionary<string, object>
                {
                    { "@CustomerId", customerId }
                };

              int row =  dbHelper.ExecuteNonQuery(query, parameters);
                return row > 0;
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في حذف العميل: {ex.Message}");
            }
        }

        /// <summary>
        /// التحقق من وجود فواتير للعميل
        /// </summary>
        private bool HasSalesInvoices(int customerId)
        {
            string query = "SELECT COUNT(*) FROM SalesInvoices WHERE CustomerId = @CustomerId";
            var parameters = new Dictionary<string, object>
            {
                { "@CustomerId", customerId }
            };

            int count = Convert.ToInt32(dbHelper.ExecuteScalar(query, parameters));
            return count > 0;
        }

        /// <summary>
        /// تحويل DataTable إلى قائمة العملاء
        /// </summary>
        private List<Customer> ConvertDataTableToCustomers(DataTable dt)
        {
            var customers = new List<Customer>();

            foreach (DataRow row in dt.Rows)
            {
                customers.Add(new Customer
                {
                    CustomerId = Convert.ToInt32(row["CustomerId"]),
                    CustomerName = row["CustomerName"].ToString(),
                    Phone = row["Phone"].ToString(),
                    Address = row["Address"].ToString(),
                    CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                });
            }

            return customers;
        }



    }



}

