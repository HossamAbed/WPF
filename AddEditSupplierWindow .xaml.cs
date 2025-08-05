// AddEditSupplierWindow.xaml.cs
using System;
using System.Collections.Generic;
using System.Data;
using System.Windows;
using System.Xml.Linq;
using WarehouseSystem.Data;

namespace WarehouseSystem.Windows
{
    public partial class AddEditSupplierWindow : Window
    {
        private readonly DatabaseHelper dbHelper;
        private readonly int? supplierId;
        private readonly bool isEditMode;

        public AddEditSupplierWindow(int? supplierId = null)
        {
            InitializeComponent();
            dbHelper = new DatabaseHelper();
            this.supplierId = supplierId;
            isEditMode = supplierId.HasValue;

            if (isEditMode)
            {
                Title = "تعديل مورد";
                LoadSupplierData();
            }
            else
            {
                Title = "إضافة مورد جديد";
                txtCreatedDate.Text = DateTime.Now.ToString("yyyy/MM/dd HH:mm");
            }
        }

        private void LoadSupplierData()
        {
            try
            {
                string query = "SELECT * FROM Suppliers WHERE SupplierId = @SupplierId";
                var parameters = new Dictionary<string, object>
                {
                    {"@SupplierId", supplierId.Value}
                };
                DataTable dt = dbHelper.ExecuteQuery(query, parameters);

                if (dt.Rows.Count == 1)
                {
                    var row = dt.Rows[0];
                    txtName.Text = row["SupplierName"].ToString();
                    txtPhone.Text = row["Phone"].ToString();
                    txtAddress.Text = row["Address"].ToString();
                    txtCreatedDate.Text = Convert.ToDateTime(row["CreatedDate"]).ToString("yyyy/MM/dd HH:mm");
                }
                else
                {
                    MessageBox.Show("تعذر تحميل بيانات المورد.", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
                    Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل بيانات المورد:\n{ex.Message}", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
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
                MessageBox.Show("يرجى إدخال اسم المورد.", "تنبيه", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                if (isEditMode)
                {
                    string updateQuery = @"UPDATE Suppliers
                                         SET SupplierName = @Name,
                                             Phone = @Phone,
                                             Address = @Address
                                         WHERE SupplierId = @SupplierId";

                    var parameters = new Dictionary<string, object>
                    {
                        {"@Name", name},
                        {"@Phone", phone},
                        {"@Address", address},
                        {"@SupplierId", supplierId.Value}
                    };

                    dbHelper.ExecuteNonQuery(updateQuery, parameters);
                    MessageBox.Show("تم تحديث بيانات المورد بنجاح!", "تم", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    string insertQuery = @"INSERT INTO Suppliers (SupplierName, Phone, Address, CreatedDate)
                                           VALUES (@Name, @Phone, @Address, @CreatedDate)";

                    var parameters = new Dictionary<string, object>
                    {
                        {"@Name", name},
                        {"@Phone", phone},
                        {"@Address", address},
                        {"@CreatedDate", DateTime.Now}
                    };

                    dbHelper.ExecuteNonQuery(insertQuery, parameters);
                    MessageBox.Show("تم إضافة المورد بنجاح!", "تم", MessageBoxButton.OK, MessageBoxImage.Information);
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
