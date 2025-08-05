using System;
using System.Collections.Generic;
using System.Data;
using System.Windows;
using WarehouseSystem.Data;

namespace WarehouseSystem.Windows
{
    public partial class AddEditCustomerWindow : Window
    {
        private readonly DatabaseHelper dbHelper;
        private readonly int? customerId;
        private readonly bool isEditMode;

        public AddEditCustomerWindow(int? customerId = null)
        {
            InitializeComponent();
            dbHelper = new DatabaseHelper();
            this.customerId = customerId;
            isEditMode = customerId.HasValue;

            if (isEditMode)
            {
                Title = "تعديل عميل";
                LoadCustomerData();
            }
            else
            {
                Title = "إضافة عميل جديد";
                txtCreatedDate.Text = DateTime.Now.ToString("yyyy/MM/dd HH:mm");
            }
        }

        private void LoadCustomerData()
        {
            try
            {
                string query = "SELECT * FROM Customers WHERE CustomerId = @CustomerId";
                var parameters = new Dictionary<string, object>
                {
                    {"@CustomerId", customerId.Value}
                };
                DataTable dt = dbHelper.ExecuteQuery(query, parameters);

                if (dt.Rows.Count == 1)
                {
                    var row = dt.Rows[0];
                    txtName.Text = row["CustomerName"].ToString();
                    txtPhone.Text = row["Phone"].ToString();
                    txtAddress.Text = row["Address"].ToString();
                    txtCreatedDate.Text = Convert.ToDateTime(row["CreatedDate"]).ToString("yyyy/MM/dd HH:mm");
                }
                else
                {
                    MessageBox.Show("تعذر تحميل بيانات العميل.", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
                    Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل بيانات العميل:\n{ex.Message}", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
                Close();
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            string name = txtName.Text.Trim();
            string phone = txtPhone.Text.Trim();
            string address = txtAddress.Text.Trim();

            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show("يرجى إدخال اسم العميل.", "تنبيه", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                if (isEditMode)
                {
                    string updateQuery = @"UPDATE Customers
                                           SET CustomerName = @Name,
                                               Phone = @Phone,
                                               Address = @Address
                                           WHERE CustomerId = @CustomerId";

                    var parameters = new Dictionary<string, object>
                    {
                        {"@Name", name},
                        {"@Phone", phone},
                        {"@Address", address},
                        {"@CustomerId", customerId.Value}
                    };

                    dbHelper.ExecuteNonQuery(updateQuery, parameters);
                    MessageBox.Show("تم تحديث بيانات العميل بنجاح!", "تم", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    string insertQuery = @"INSERT INTO Customers (CustomerName, Phone, Address, CreatedDate)
                                           VALUES (@Name, @Phone, @Address, @CreatedDate)";

                    var parameters = new Dictionary<string, object>
                    {
                        {"@Name", name},
                        {"@Phone", phone},
                        {"@Address", address},
                        {"@CreatedDate", DateTime.Now}
                    };

                    dbHelper.ExecuteNonQuery(insertQuery, parameters);
                    MessageBox.Show("تم إضافة العميل بنجاح!", "تم", MessageBoxButton.OK, MessageBoxImage.Information);
                }

                DialogResult = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ أثناء الحفظ:\n{ex.Message}", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
