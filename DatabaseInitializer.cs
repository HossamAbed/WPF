using System;
using Microsoft.Data.SqlClient;
using System.IO;
using System.Windows;

namespace WarehouseSystem.Data
{
    public class DatabaseInitializer
    {
        private readonly string _connectionString;
        private readonly string _masterConnectionString;

        public DatabaseInitializer()
        {
            _connectionString = @"Data Source=(LocalDB)\MSSQLLocalDB;AttachDbFilename=|DataDirectory|\WarehouseDB.mdf;Integrated Security=True;Connect Timeout=30";
            _masterConnectionString = @"Data Source=(LocalDB)\MSSQLLocalDB;Initial Catalog=master;Integrated Security=True;Connect Timeout=30";
        }

        public bool InitializeDatabase()
        {
            try
            {
                // إنشاء مجلد البيانات إذا لم يكن موجوداً
                string dataDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");
                if (!Directory.Exists(dataDirectory))
                {
                    Directory.CreateDirectory(dataDirectory);
                }

                // تعيين مجلد البيانات
                AppDomain.CurrentDomain.SetData("DataDirectory", dataDirectory);

                // التحقق من وجود قاعدة البيانات
                string dbPath = Path.Combine(dataDirectory, "WarehouseDB.mdf");

                if (!File.Exists(dbPath))
                {
                    return CreateDatabase();
                }
                else
                {
                    // التحقق من أن الجداول موجودة
                    return VerifyDatabaseStructure();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تهيئة قاعدة البيانات: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        private bool CreateDatabase()
        {
            try
            {
                // إنشاء قاعدة البيانات
                string dataDirectory = AppDomain.CurrentDomain.GetData("DataDirectory").ToString();
                string dbPath = Path.Combine(dataDirectory, "WarehouseDB.mdf");
                string logPath = Path.Combine(dataDirectory, "WarehouseDB_Log.ldf");

                string createDbQuery = $@"
                    CREATE DATABASE WarehouseDB 
                    ON (NAME = 'WarehouseDB', FILENAME = '{dbPath}')
                    LOG ON (NAME = 'WarehouseDB_Log', FILENAME = '{logPath}')";

                using (var connection = new SqlConnection(_masterConnectionString))
                {
                    connection.Open();
                    using (var command = new SqlCommand(createDbQuery, connection))
                    {
                        command.ExecuteNonQuery();
                    }
                }

                // إنشاء الجداول
                return CreateTables();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في إنشاء قاعدة البيانات: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        private bool CreateTables()
        {
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                {
                    connection.Open();

                    // إنشاء جدول الموردين
                    string createSuppliersTable = @"
                CREATE TABLE Suppliers (
                    SupplierId INT IDENTITY(1,1) PRIMARY KEY,
                    SupplierName NVARCHAR(100) NOT NULL,
                    Phone NVARCHAR(20),
                    Address NVARCHAR(200),
                    CreatedDate DATETIME DEFAULT GETDATE()
                )";

                    // إنشاء جدول العملاء
                    string createCustomersTable = @"
                CREATE TABLE Customers (
                    CustomerId INT IDENTITY(1,1) PRIMARY KEY,
                    CustomerName NVARCHAR(100) NOT NULL,
                    Phone NVARCHAR(20),
                    Address NVARCHAR(200),
                    CreatedDate DATETIME DEFAULT GETDATE()
                )";

                   
                    // ✅ إنشاء جدول المنتجات مع ImagePath بدل Binary
                    string createProductsTable = @"
                CREATE TABLE Products (
                    ProductId INT IDENTITY(1,1) PRIMARY KEY,
                    Barcode NVARCHAR(50) UNIQUE NOT NULL,
                    ProductName NVARCHAR(100) NOT NULL,
                    ReferencePrice DECIMAL(10,2) NOT NULL DEFAULT 0,
                    MinimumStock INT DEFAULT 5,
                    ImagePath NVARCHAR(500) NULL,
                    CreatedDate DATETIME DEFAULT GETDATE()
                )";

                    // إنشاء جدول فواتير الشراء
                    string createPurchaseInvoicesTable = @"
                CREATE TABLE PurchaseInvoices (
                    InvoiceId INT IDENTITY(1,1) PRIMARY KEY,
                    InvoiceNumber NVARCHAR(50) NOT NULL,
                    SupplierId INT NOT NULL,
                    InvoiceDate DATE NOT NULL,
                    TotalAmount DECIMAL(12,2) DEFAULT 0,
                    Notes NVARCHAR(500),
                    CreatedDate DATETIME DEFAULT GETDATE(),
                    FOREIGN KEY (SupplierId) REFERENCES Suppliers(SupplierId)
                )";

                    // إنشاء جدول تفاصيل فواتير الشراء
                    string createPurchaseDetailsTable = @"
                CREATE TABLE PurchaseInvoiceDetails (
                    DetailId INT IDENTITY(1,1) PRIMARY KEY,
                    InvoiceId INT NOT NULL,
                    ProductId INT NOT NULL,
                    Quantity INT NOT NULL,
                    UnitPrice DECIMAL(10,2) NOT NULL,
                    TotalPrice AS (Quantity * UnitPrice),
                    FOREIGN KEY (InvoiceId) REFERENCES PurchaseInvoices(InvoiceId) ON DELETE CASCADE,
                    FOREIGN KEY (ProductId) REFERENCES Products(ProductId)
                )";

                    // إنشاء جدول فواتير البيع
                    string createSalesInvoicesTable = @"
                CREATE TABLE SalesInvoices (
                    InvoiceId INT IDENTITY(1,1) PRIMARY KEY,
                    InvoiceNumber NVARCHAR(50) NOT NULL,
                    CustomerId INT NOT NULL,
                    InvoiceDate DATE NOT NULL,
                    TotalAmount DECIMAL(12,2) DEFAULT 0,
                    Notes NVARCHAR(500),
                    CreatedDate DATETIME DEFAULT GETDATE(),
                    FOREIGN KEY (CustomerId) REFERENCES Customers(CustomerId)
                )";

                    // إنشاء جدول تفاصيل فواتير البيع
                    string createSalesDetailsTable = @"
                CREATE TABLE SalesInvoiceDetails (
                    DetailId INT IDENTITY(1,1) PRIMARY KEY,
                    InvoiceId INT NOT NULL,
                    ProductId INT NOT NULL,
                    Quantity INT NOT NULL,
                    UnitPrice DECIMAL(10,2) NOT NULL,
                    TotalPrice AS (Quantity * UnitPrice),
                    FOREIGN KEY (InvoiceId) REFERENCES SalesInvoices(InvoiceId) ON DELETE CASCADE,
                    FOREIGN KEY (ProductId) REFERENCES Products(ProductId)
                )";

                    // إنشاء جدول حركة المخزون
                    string createStockMovementsTable = @"
                CREATE TABLE StockMovements (
                    MovementId INT IDENTITY(1,1) PRIMARY KEY,
                    ProductId INT NOT NULL,
                    MovementType NVARCHAR(10) NOT NULL,
                    Quantity INT NOT NULL,
                    UnitCost DECIMAL(10,2),
                    RemainingQuantity INT NOT NULL,
                    ReferenceId INT,
                    ReferenceType NVARCHAR(10),
                    MovementDate DATETIME DEFAULT GETDATE(),
                    FOREIGN KEY (ProductId) REFERENCES Products(ProductId)
                )";

                    // تنفيذ الاستعلامات
                    string[] tables = {
                createSuppliersTable,
                createCustomersTable,
                createProductsTable,
                createPurchaseInvoicesTable,
                createPurchaseDetailsTable,
                createSalesInvoicesTable,
                createSalesDetailsTable,
                createStockMovementsTable
            };

                    foreach (string tableQuery in tables)
                    {
                        using (var command = new SqlCommand(tableQuery, connection))
                        {
                            command.ExecuteNonQuery();
                        }
                    }

                    // إنشاء الفهارس
                    CreateIndexes(connection);

                    // إدراج البيانات التجريبية
                    InsertSampleData(connection);
                }

                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في إنشاء الجداول: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }
        private void CreateIndexes(SqlConnection connection)
        {
            string[] indexes = {
                "CREATE INDEX IX_Products_Barcode ON Products(Barcode)",
                "CREATE INDEX IX_StockMovements_ProductId ON StockMovements(ProductId)",
                "CREATE INDEX IX_PurchaseInvoices_Date ON PurchaseInvoices(InvoiceDate)",
                "CREATE INDEX IX_SalesInvoices_Date ON SalesInvoices(InvoiceDate)"
            };

            foreach (string indexQuery in indexes)
            {
                try
                {
                    using (var command = new SqlCommand(indexQuery, connection))
                    {
                        command.ExecuteNonQuery();
                    }
                }
                catch
                {
                    // تجاهل أخطاء الفهارس إذا كانت موجودة
                }
            }
        }
        public static byte[] LoadProductImage(string imagePath)
        {
            try
            {
                if (string.IsNullOrEmpty(imagePath)) return null;

                string imagesFolder = DatabaseHelper.GetProductImagesFolder();
                string fullPath = Path.Combine(imagesFolder, imagePath);

                if (File.Exists(fullPath))
                {
                    return File.ReadAllBytes(fullPath);
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        private void InsertSampleData(SqlConnection connection)
        {
            try
            {
                // إدراج موردين تجريبيين
                string insertSuppliers = @"
                    INSERT INTO Suppliers (SupplierName, Phone, Address) VALUES 
                    (N'شركة الأهرام للتوريدات', '01012345678', N'القاهرة - المعادي'),
                    (N'مؤسسة النيل التجارية', '01098765432', N'الجيزة - الدقي'),
                    (N'شركة الدلتا للمواد الغذائية', '01155667788', N'الإسكندرية - سموحة')";

                using (var command = new SqlCommand(insertSuppliers, connection))
                {
                    command.ExecuteNonQuery();
                }

                // إدراج عملاء تجريبيين
                string insertCustomers = @"
                    INSERT INTO Customers (CustomerName, Phone, Address) VALUES 
                    (N'محمد أحمد', '01011111111', N'القاهرة - مدينة نصر'),
                    (N'فاطمة محمود', '01022222222', N'الجيزة - الهرم'),
                    (N'أحمد علي', '01033333333', N'القاهرة - مصر الجديدة')";

                using (var command = new SqlCommand(insertCustomers, connection))
                {
                    command.ExecuteNonQuery();
                }

                // إدراج منتجات تجريبية
                string insertProducts = @"
                    INSERT INTO Products (Barcode, ProductName, ReferencePrice) VALUES 
                    ('1234567890123', N'أرز أبيض كيس 5 كيلو', 45.00),
                    ('1234567890124', N'سكر أبيض كيس 2 كيلو', 28.00),
                    ('1234567890125', N'زيت عباد الشمس 1 لتر', 35.00),
                    ('1234567890126', N'دقيق أبيض كيس 2 كيلو', 22.00),
                    ('1234567890127', N'شاي أحمر علبة 100 جرام', 15.00),
                    ('1234567890128', N'مكرونة إسباجيتي 500 جرام', 8.50),
                    ('1234567890129', N'عدس أحمر كيس 1 كيلو', 18.00),
                    ('1234567890130', N'فول مدمس علبة 400 جرام', 12.00)";

                using (var command = new SqlCommand(insertProducts, connection))
                {
                    command.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                // تجاهل أخطاء البيانات التجريبية
                System.Diagnostics.Debug.WriteLine($"خطأ في إدراج البيانات التجريبية: {ex.Message}");
            }
        }

        private bool VerifyDatabaseStructure()
        {
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                {
                    connection.Open();

                    // التحقق من وجود الجداول الأساسية
                    string checkTablesQuery = @"
                        SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES 
                        WHERE TABLE_NAME IN ('Products', 'Suppliers', 'Customers', 'PurchaseInvoices', 'SalesInvoices', 'StockMovements')";

                    using (var command = new SqlCommand(checkTablesQuery, connection))
                    {
                        int tableCount = Convert.ToInt32(command.ExecuteScalar());
                        return tableCount == 6; // يجب أن تكون 6 جداول أساسية
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في التحقق من هيكل قاعدة البيانات: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        public bool BackupDatabase(string backupPath)
        {
            try
            {
                string dataDirectory = AppDomain.CurrentDomain.GetData("DataDirectory")?.ToString()
                    ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");

                string sourceDbPath = Path.Combine(dataDirectory, "WarehouseDB.mdf");
                string sourceLogPath = Path.Combine(dataDirectory, "WarehouseDB_Log.ldf");

                if (!File.Exists(sourceDbPath))
                    return false;

                string backupDbPath = Path.Combine(backupPath, $"WarehouseDB_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.mdf");
                string backupLogPath = Path.Combine(backupPath, $"WarehouseDB_Log_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.ldf");

                // إنشاء مجلد النسخ الاحتياطي إذا لم يكن موجوداً
                Directory.CreateDirectory(backupPath);

                File.Copy(sourceDbPath, backupDbPath);
                if (File.Exists(sourceLogPath))
                    File.Copy(sourceLogPath, backupLogPath);

                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في نسخ قاعدة البيانات احتياطياً: {ex.Message}", "خطأ",
                               MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }
    }
}