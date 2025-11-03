//using System;

using OfficeOpenXml;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using WarehouseSystem.Data;
using WarehouseSystem.Models;

namespace WarehouseSystem.Services
{
    public class SalesInvoiceService
    {
        private readonly DatabaseHelper _dbHelper;

        public SalesInvoiceService()
        {
            _dbHelper = new DatabaseHelper();
        }

        #region فواتير البيع الأساسية

        /// <summary>
        /// الحصول على جميع فواتير البيع
        /// </summary>
        public List<SalesInvoice> GetAllSalesInvoices()
        {
            string query = @"
                SELECT si.*, c.CustomerName 
                FROM SalesInvoices si
                INNER JOIN Customers c ON si.CustomerId = c.CustomerId
                ORDER BY si.InvoiceDate DESC, si.CreatedDate DESC";

            var dt = _dbHelper.ExecuteQuery(query);
            return ConvertDataTableToSalesInvoices(dt);
        }

        public List<SalesInvoiceDetail> GetSalesInvoiceDetailsWithImages(int invoiceId)
        {
            string query = @"
        SELECT 
            sid.DetailId,
            sid.InvoiceId,
            sid.ProductId,
            sid.Quantity,
            sid.UnitPrice,
            sid.TotalPrice,
            p.ProductName, 
            p.Barcode,
            p.ProductImage -- ✅ إضافة الصورة
        FROM SalesInvoiceDetails sid
        INNER JOIN Products p ON sid.ProductId = p.ProductId
        WHERE sid.InvoiceId = @InvoiceId
        ORDER BY sid.DetailId";

            var parameters = new Dictionary<string, object>
    {
        { "@InvoiceId", invoiceId }
    };

            var dt = _dbHelper.ExecuteQuery(query, parameters);
            return ConvertDataTableToSalesDetailsWithImages(dt);
        }
        /// <summary>
        /// الحصول على فاتورة بيع محددة
        /// </summary>
        public SalesInvoice GetSalesInvoiceById(int invoiceId)
        {
            string query = @"
                SELECT si.*, c.CustomerName 
                FROM SalesInvoices si
                INNER JOIN Customers c ON si.CustomerId = c.CustomerId
                WHERE si.InvoiceId = @InvoiceId";

            var parameters = new Dictionary<string, object>
            {
                { "@InvoiceId", invoiceId }
            };

            var dt = _dbHelper.ExecuteQuery(query, parameters);
            var invoices = ConvertDataTableToSalesInvoices(dt);
            return invoices.FirstOrDefault();
        }

        /// <summary>
        /// تحويل DataTable إلى قائمة تفاصيل فواتير البيع مع الصور
        /// </summary>
        private List<SalesInvoiceDetail> ConvertDataTableToSalesDetailsWithImages(DataTable dt)
        {
            var details = new List<SalesInvoiceDetail>();

            foreach (DataRow row in dt.Rows)
            {
                details.Add(new SalesInvoiceDetail
                {
                    DetailId = Convert.ToInt32(row["DetailId"]),
                    InvoiceId = Convert.ToInt32(row["InvoiceId"]),
                    ProductId = Convert.ToInt32(row["ProductId"]),
                    ProductName = row["ProductName"].ToString(),
                    Barcode = row["Barcode"].ToString(),
                    Quantity = Convert.ToInt32(row["Quantity"]),
                    UnitPrice = Convert.ToDecimal(row["UnitPrice"]),
                    TotalPrice = Convert.ToDecimal(row["TotalPrice"]),
                    ProductImage = row["ProductImage"] is DBNull ? null : (byte[])row["ProductImage"] // ✅
                });
            }

            return details;
        }
        /// <summary>
        /// إضافة فاتورة بيع جديدة
        /// </summary>
        public int AddSalesInvoice(SalesInvoice invoice, List<SalesInvoiceDetail> details)
        {
            // التحقق من عدم تكرار رقم الفاتورة
            if (IsInvoiceNumberExists(invoice.InvoiceNumber))
            {
                throw new Exception("رقم الفاتورة موجود مسبقاً");
            }

            // التحقق من توفر الكميات المطلوبة
            foreach (var detail in details)
            {
                int availableStock = GetProductAvailableStock(detail.ProductId);
                if (availableStock < detail.Quantity)
                {
                    var productName = GetProductName(detail.ProductId);
                    throw new Exception($"الكمية المطلوبة للمنتج '{productName}' غير متوفرة. المتوفر: {availableStock}, المطلوب: {detail.Quantity}");
                }
            }

            // إدراج الفاتورة الأساسية
            string insertInvoiceQuery = @"
                INSERT INTO SalesInvoices (InvoiceNumber, CustomerId, InvoiceDate, TotalAmount, Notes)
                OUTPUT INSERTED.InvoiceId
                VALUES (@InvoiceNumber, @CustomerId, @InvoiceDate, @TotalAmount, @Notes)";

            var invoiceParams = new Dictionary<string, object>
            {
                { "@InvoiceNumber", invoice.InvoiceNumber },
                { "@CustomerId", invoice.CustomerId },
                { "@InvoiceDate", invoice.InvoiceDate },
                { "@TotalAmount", details.Sum(d => d.TotalPrice) },
                { "@Notes", invoice.Notes ?? string.Empty }
            };

            int invoiceId = Convert.ToInt32(_dbHelper.ExecuteScalar(insertInvoiceQuery, invoiceParams));

            // إدراج تفاصيل الفاتورة وتحديث المخزون
            foreach (var detail in details)
            {
                AddSalesInvoiceDetail(invoiceId, detail);
                UpdateStockForSale(detail.ProductId, detail.Quantity, invoiceId);
            }

            return invoiceId;
        }

        /// <summary>
        /// تعديل فاتورة بيع موجودة
        /// </summary>
        public void UpdateSalesInvoice(SalesInvoice invoice, List<SalesInvoiceDetail> details)
        {
            // الحصول على التفاصيل القديمة لعكس تأثيرها على المخزون
            var oldDetails = GetSalesInvoiceDetails(invoice.InvoiceId);

            // عكس تأثير الفاتورة القديمة على المخزون
            foreach (var oldDetail in oldDetails)
            {
                ReverseStockForSale(oldDetail.ProductId, oldDetail.Quantity, invoice.InvoiceId);
            }

            // التحقق من توفر الكميات المطلوبة للتفاصيل الجديدة
            foreach (var detail in details)
            {
                int availableStock = GetProductAvailableStock(detail.ProductId);
                if (availableStock < detail.Quantity)
                {
                    var productName = GetProductName(detail.ProductId);
                    throw new Exception($"الكمية المطلوبة للمنتج '{productName}' غير متوفرة. المتوفر: {availableStock}, المطلوب: {detail.Quantity}");
                }
            }

            // تحديث الفاتورة الأساسية
            string updateInvoiceQuery = @"
                UPDATE SalesInvoices 
                SET InvoiceNumber = @InvoiceNumber, 
                    CustomerId = @CustomerId, 
                    InvoiceDate = @InvoiceDate, 
                    TotalAmount = @TotalAmount, 
                    Notes = @Notes
                WHERE InvoiceId = @InvoiceId";

            var invoiceParams = new Dictionary<string, object>
            {
                { "@InvoiceId", invoice.InvoiceId },
                { "@InvoiceNumber", invoice.InvoiceNumber },
                { "@CustomerId", invoice.CustomerId },
                { "@InvoiceDate", invoice.InvoiceDate },
                { "@TotalAmount", details.Sum(d => d.TotalPrice) },
                { "@Notes", invoice.Notes ?? string.Empty }
            };

            _dbHelper.ExecuteNonQuery(updateInvoiceQuery, invoiceParams);

            // حذف التفاصيل القديمة
            DeleteSalesInvoiceDetails(invoice.InvoiceId);

            // إضافة التفاصيل الجديدة وتحديث المخزون
            foreach (var detail in details)
            {
                AddSalesInvoiceDetail(invoice.InvoiceId, detail);
                UpdateStockForSale(detail.ProductId, detail.Quantity, invoice.InvoiceId);
            }
        }

        /// <summary>
        /// حذف فاتورة بيع
        /// </summary>
        public void DeleteSalesInvoice(int invoiceId)
        {
            // الحصول على تفاصيل الفاتورة لعكس تأثيرها على المخزون
            var details = GetSalesInvoiceDetails(invoiceId);

            // عكس تأثير الفاتورة على المخزون
            foreach (var detail in details)
            {
                ReverseStockForSale(detail.ProductId, detail.Quantity, invoiceId);
            }

            // حذف الفاتورة (سيتم حذف التفاصيل تلقائياً بسبب CASCADE)
            string deleteQuery = "DELETE FROM SalesInvoices WHERE InvoiceId = @InvoiceId";
            var parameters = new Dictionary<string, object>
            {
                { "@InvoiceId", invoiceId }
            };

            _dbHelper.ExecuteNonQuery(deleteQuery, parameters);
        }

        #endregion

        #region تفاصيل فواتير البيع

        /// <summary>
        /// الحصول على تفاصيل فاتورة بيع
        /// </summary>
        public List<SalesInvoiceDetail> GetSalesInvoiceDetails(int invoiceId)
        {
            string query = @"
                SELECT sid.*, p.ProductName, p.Barcode
                FROM SalesInvoiceDetails sid
                INNER JOIN Products p ON sid.ProductId = p.ProductId
                WHERE sid.InvoiceId = @InvoiceId
                ORDER BY sid.DetailId";

            var parameters = new Dictionary<string, object>
            {
                { "@InvoiceId", invoiceId }
            };

            var dt = _dbHelper.ExecuteQuery(query, parameters);
            return ConvertDataTableToSalesDetails(dt);
        }

        /// <summary>
        /// إضافة تفصيلة فاتورة بيع
        /// </summary>
        private void AddSalesInvoiceDetail(int invoiceId, SalesInvoiceDetail detail)
        {
            string query = @"
                INSERT INTO SalesInvoiceDetails (InvoiceId, ProductId, Quantity, UnitPrice)
                VALUES (@InvoiceId, @ProductId, @Quantity, @UnitPrice)";

            var parameters = new Dictionary<string, object>
            {
                { "@InvoiceId", invoiceId },
                { "@ProductId", detail.ProductId },
                { "@Quantity", detail.Quantity },
                { "@UnitPrice", detail.UnitPrice }
            };

            _dbHelper.ExecuteNonQuery(query, parameters);
        }

        /// <summary>
        /// حذف تفاصيل فاتورة بيع
        /// </summary>
        private void DeleteSalesInvoiceDetails(int invoiceId)
        {
            string query = "DELETE FROM SalesInvoiceDetails WHERE InvoiceId = @InvoiceId";
            var parameters = new Dictionary<string, object>
            {
                { "@InvoiceId", invoiceId }
            };

            _dbHelper.ExecuteNonQuery(query, parameters);
        }

        #endregion

        #region إدارة المخزون

        /// <summary>
        /// تحديث المخزون عند البيع (خصم من المخزون)
        /// </summary>
        private void UpdateStockForSale(int productId, int quantity, int invoiceId)
        {
            // استخدام FIFO لخصم الكمية من أقدم المخزون
            string query = @"
                WITH StockToDeduct AS (
                    SELECT MovementId, RemainingQuantity,
                           ROW_NUMBER() OVER (ORDER BY MovementDate, MovementId) as RowNum
                    FROM StockMovements 
                    WHERE ProductId = @ProductId AND MovementType = 'IN' AND RemainingQuantity > 0
                )
                UPDATE StockMovements 
                SET RemainingQuantity = CASE 
                    WHEN RemainingQuantity >= @QuantityToDeduct 
                    THEN RemainingQuantity - @QuantityToDeduct
                    ELSE 0 
                END
                WHERE MovementId IN (
                    SELECT MovementId FROM StockToDeduct WHERE RowNum = 1
                ) AND @QuantityToDeduct > 0";

            int remainingQuantity = quantity;

            while (remainingQuantity > 0)
            {
                // العثور على أقدم حركة مخزون متاحة
                string findQuery = @"
                    SELECT TOP 1 MovementId, RemainingQuantity 
                    FROM StockMovements 
                    WHERE ProductId = @ProductId AND MovementType = 'IN' AND RemainingQuantity > 0
                    ORDER BY MovementDate, MovementId";

                var findParams = new Dictionary<string, object>
                {
                    { "@ProductId", productId }
                };

                var dt = _dbHelper.ExecuteQuery(findQuery, findParams);
                if (dt.Rows.Count == 0)
                {
                    throw new Exception("لا توجد كمية كافية في المخزون");
                }

                var row = dt.Rows[0];
                int movementId = Convert.ToInt32(row["MovementId"]);
                int availableQuantity = Convert.ToInt32(row["RemainingQuantity"]);

                int quantityToDeduct = Math.Min(remainingQuantity, availableQuantity);

                // خصم الكمية من هذه الحركة
                string updateQuery = @"
                    UPDATE StockMovements 
                    SET RemainingQuantity = RemainingQuantity - @QuantityToDeduct 
                    WHERE MovementId = @MovementId";

                var updateParams = new Dictionary<string, object>
                {
                    { "@MovementId", movementId },
                    { "@QuantityToDeduct", quantityToDeduct }
                };

                _dbHelper.ExecuteNonQuery(updateQuery, updateParams);

                remainingQuantity -= quantityToDeduct;
            }

            // إضافة حركة البيع للتسجيل
            string insertSaleQuery = @"
                INSERT INTO StockMovements (ProductId, MovementType, Quantity, UnitCost, RemainingQuantity, ReferenceId, ReferenceType)
                VALUES (@ProductId, 'OUT', @Quantity, 0, 0, @ReferenceId, 'SALES')";

            var saleParams = new Dictionary<string, object>
            {
                { "@ProductId", productId },
                { "@Quantity", quantity },
                { "@ReferenceId", invoiceId }
            };

            _dbHelper.ExecuteNonQuery(insertSaleQuery, saleParams);
        }

        /// <summary>
        /// عكس تأثير المخزون عند تعديل أو حذف فاتورة بيع
        /// </summary>
        private void ReverseStockForSale(int productId, int quantity, int invoiceId)
        {
            // حذف حركة البيع
            string deleteSaleQuery = @"
                DELETE FROM StockMovements 
                WHERE ProductId = @ProductId AND ReferenceId = @ReferenceId 
                AND ReferenceType = 'SALES' AND MovementType = 'OUT'";

            var deleteParams = new Dictionary<string, object>
            {
                { "@ProductId", productId },
                { "@ReferenceId", invoiceId }
            };

            _dbHelper.ExecuteNonQuery(deleteSaleQuery, deleteParams);

            // إعادة الكمية للمخزون (نوزعها على أحدث الحركات أولاً)
            int remainingQuantity = quantity;

            while (remainingQuantity > 0)
            {
                // العثور على أحدث حركة دخول للمنتج
                string findQuery = @"
                    SELECT TOP 1 MovementId, RemainingQuantity, (Quantity - RemainingQuantity) as UsedQuantity
                    FROM StockMovements 
                    WHERE ProductId = @ProductId AND MovementType = 'IN'
                    ORDER BY MovementDate DESC, MovementId DESC";

                var findParams = new Dictionary<string, object>
                {
                    { "@ProductId", productId }
                };

                var dt = _dbHelper.ExecuteQuery(findQuery, findParams);
                if (dt.Rows.Count == 0)
                {
                    // إنشاء حركة مخزون جديدة للكمية المعادة
                    string insertQuery = @"
                        INSERT INTO StockMovements (ProductId, MovementType, Quantity, UnitCost, RemainingQuantity, ReferenceId, ReferenceType)
                        VALUES (@ProductId, 'IN', @Quantity, 0, @Quantity, @ReferenceId, 'RETURN')";

                    var insertParams = new Dictionary<string, object>
                    {
                        { "@ProductId", productId },
                        { "@Quantity", remainingQuantity },
                        { "@ReferenceId", invoiceId }
                    };

                    _dbHelper.ExecuteNonQuery(insertQuery, insertParams);
                    break;
                }

                var row = dt.Rows[0];
                int movementId = Convert.ToInt32(row["MovementId"]);
                int currentRemaining = Convert.ToInt32(row["RemainingQuantity"]);
                int usedQuantity = Convert.ToInt32(row["UsedQuantity"]);

                int quantityToRestore = Math.Min(remainingQuantity, usedQuantity);

                if (quantityToRestore > 0)
                {
                    // إعادة الكمية لهذه الحركة
                    string restoreQuery = @"
                        UPDATE StockMovements 
                        SET RemainingQuantity = RemainingQuantity + @QuantityToRestore 
                        WHERE MovementId = @MovementId";

                    var restoreParams = new Dictionary<string, object>
                    {
                        { "@MovementId", movementId },
                        { "@QuantityToRestore", quantityToRestore }
                    };

                    _dbHelper.ExecuteNonQuery(restoreQuery, restoreParams);

                    remainingQuantity -= quantityToRestore;
                }
                else
                {
                    break;
                }
            }
        }

        /// <summary>
        /// الحصول على الكمية المتاحة للمنتج
        /// </summary>
        public int GetProductAvailableStock(int productId)
        {
            string query = @"
                SELECT ISNULL(SUM(RemainingQuantity), 0)
                FROM StockMovements 
                WHERE ProductId = @ProductId AND MovementType = 'IN' AND RemainingQuantity > 0";

            var parameters = new Dictionary<string, object>
            {
                { "@ProductId", productId }
            };

            var result = _dbHelper.ExecuteScalar(query, parameters);
            return Convert.ToInt32(result);
        }

        /// <summary>
        /// الحصول على معلومات المخزون للمنتج
        /// </summary>
        public ProductStockInfo GetProductStockInfo(int productId)
        {
            string query = @"
                SELECT p.ProductId, p.ProductName, p.ReferencePrice, p.MinimumStock,
                       ISNULL(SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.RemainingQuantity ELSE 0 END), 0) as CurrentStock
                FROM Products p
                LEFT JOIN StockMovements sm ON p.ProductId = sm.ProductId AND sm.RemainingQuantity > 0
                WHERE p.ProductId = @ProductId
                GROUP BY p.ProductId, p.ProductName, p.ReferencePrice, p.MinimumStock";

            var parameters = new Dictionary<string, object>
            {
                { "@ProductId", productId }
            };

            var dt = _dbHelper.ExecuteQuery(query, parameters);
            if (dt.Rows.Count == 0) return null;

            var row = dt.Rows[0];
            return new ProductStockInfo
            {
                ProductId = Convert.ToInt32(row["ProductId"]),
                ProductName = row["ProductName"].ToString(),
                ReferencePrice = Convert.ToDecimal(row["ReferencePrice"]),
                MinimumStock = Convert.ToInt32(row["MinimumStock"]),
                CurrentStock = Convert.ToInt32(row["CurrentStock"]),
                IsLowStock = Convert.ToInt32(row["CurrentStock"]) <= Convert.ToInt32(row["MinimumStock"])
            };
        }

        #endregion

        #region استيراد من Excel

        /// <summary>
        /// قراءة تفاصيل فاتورة بيع من ملف Excel
        /// </summary>
        public List<SalesInvoiceDetail> ReadSalesInvoiceDetailsFromExcel(string filePath)
        {
            var details = new List<SalesInvoiceDetail>();

            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage(new FileInfo(filePath)))
            {
                var worksheet = package.Workbook.Worksheets[0];
                int rowCount = worksheet.Dimension.Rows;

                for (int row = 2; row <= rowCount; row++) // افتراض وجود headers في الصف الأول
                {
                    string barcode = worksheet.Cells[row, 1].Text?.Trim();
                    if (string.IsNullOrEmpty(barcode)) continue;

                    int quantity = int.Parse(worksheet.Cells[row, 2].Text);
                    decimal unitPrice = decimal.Parse(worksheet.Cells[row, 3].Text);

                    details.Add(new SalesInvoiceDetail
                    {
                        Barcode = barcode,
                        Quantity = quantity,
                        UnitPrice = unitPrice
                    });
                }
            }

            return details;
        }

        #endregion

        #region تحميل المنتجات للواجهة

        /// <summary>
        /// تحميل المنتجات مع معلومات المخزون
        /// </summary>
        public List<ProductViewModelInSales> LoadProducts()
        {
            var allProducts = new List<ProductViewModelInSales>();
            try
            {
                string query = @"
           SELECT 
                p.ProductId,
                p.ProductName,
                p.Barcode,
                p.ReferencePrice,
                p.MinimumStock,
                p.CreatedDate,
                p.ProductImage, -- ✅ إضافة الصورة
                ISNULL(SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.RemainingQuantity ELSE 0 END), 0) AS CurrentStock
            FROM 
                Products p
            LEFT JOIN 
                StockMovements sm ON p.ProductId = sm.ProductId AND sm.RemainingQuantity > 0
            GROUP BY 
                p.ProductId, p.ProductName, p.Barcode, p.ReferencePrice, p.MinimumStock, p.CreatedDate, p.ProductImage
            ORDER BY 
                p.ProductName";

                DataTable dt = _dbHelper.ExecuteQuery(query);

                foreach (DataRow row in dt.Rows)
                {
                    allProducts.Add(new ProductViewModelInSales
                    {
                        ProductId = Convert.ToInt32(row["ProductId"]),
                        Barcode = row["Barcode"].ToString(),
                        ProductName = row["ProductName"].ToString(),
                        ReferencePrice = Convert.ToDecimal(row["ReferencePrice"]),
                        MinimumStock = Convert.ToInt32(row["MinimumStock"]),
                        CurrentStock = Convert.ToInt32(row["CurrentStock"]),
                        CreatedDate = Convert.ToDateTime(row["CreatedDate"]),
                        ProductImage = row["ProductImage"] is DBNull ? null : (byte[])row["ProductImage"] // ✅
                    });
                }

                return allProducts;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل المنتجات:\n{ex.Message}", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return allProducts;
            }
        }

        #endregion

        #region الدوال المساعدة

        /// <summary>
        /// التحقق من وجود رقم فاتورة
        /// </summary>
        private bool IsInvoiceNumberExists(string invoiceNumber)
        {
            string query = "SELECT COUNT(*) FROM SalesInvoices WHERE InvoiceNumber = @InvoiceNumber";
            var parameters = new Dictionary<string, object>
            {
                { "@InvoiceNumber", invoiceNumber }
            };

            int count = Convert.ToInt32(_dbHelper.ExecuteScalar(query, parameters));
            return count > 0;
        }

        /// <summary>
        /// الحصول على اسم المنتج
        /// </summary>
        private string GetProductName(int productId)
        {
            string query = "SELECT ProductName FROM Products WHERE ProductId = @ProductId";
            var parameters = new Dictionary<string, object>
            {
                { "@ProductId", productId }
            };

            var result = _dbHelper.ExecuteScalar(query, parameters);
            return result?.ToString() ?? "غير معروف";
        }

        /// <summary>
        /// تحويل DataTable إلى قائمة فواتير البيع
        /// </summary>
        private List<SalesInvoice> ConvertDataTableToSalesInvoices(DataTable dt)
        {
            var invoices = new List<SalesInvoice>();

            foreach (DataRow row in dt.Rows)
            {
                invoices.Add(new SalesInvoice
                {
                    InvoiceId = Convert.ToInt32(row["InvoiceId"]),
                    InvoiceNumber = row["InvoiceNumber"].ToString(),
                    CustomerId = Convert.ToInt32(row["CustomerId"]),
                    CustomerName = row["CustomerName"].ToString(),
                    InvoiceDate = Convert.ToDateTime(row["InvoiceDate"]),
                    TotalAmount = Convert.ToDecimal(row["TotalAmount"]),
                    Notes = row["Notes"].ToString(),
                    CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                });
            }

            return invoices;
        }

        /// <summary>
        /// تحويل DataTable إلى قائمة تفاصيل فواتير البيع
        /// </summary>
        private List<SalesInvoiceDetail> ConvertDataTableToSalesDetails(DataTable dt)
        {
            var details = new List<SalesInvoiceDetail>();

            foreach (DataRow row in dt.Rows)
            {
                details.Add(new SalesInvoiceDetail
                {
                    DetailId = Convert.ToInt32(row["DetailId"]),
                    InvoiceId = Convert.ToInt32(row["InvoiceId"]),
                    ProductId = Convert.ToInt32(row["ProductId"]),
                    ProductName = row["ProductName"].ToString(),
                    Barcode = row["Barcode"].ToString(),
                    Quantity = Convert.ToInt32(row["Quantity"]),
                    UnitPrice = Convert.ToDecimal(row["UnitPrice"]),
                    TotalPrice = Convert.ToDecimal(row["TotalPrice"])
                });
            }

            return details;
        }

        /// <summary>
        /// توليد رقم فاتورة تلقائي
        /// </summary>
        public string GenerateInvoiceNumber()
        {
            string query = @"
                SELECT ISNULL(MAX(CAST(SUBSTRING(InvoiceNumber, 3, LEN(InvoiceNumber)-2) AS INT)), 0) + 1
                FROM SalesInvoices 
                WHERE InvoiceNumber LIKE 'S%' AND ISNUMERIC(SUBSTRING(InvoiceNumber, 3, LEN(InvoiceNumber)-2)) = 1";

            var nextNumber = Convert.ToInt32(_dbHelper.ExecuteScalar(query));
            return $"S{nextNumber:D6}"; // مثل S000001
        }

        #endregion

        #region الفئات المساعدة

        /// <summary>
        /// نموذج المنتج للبيع مع معلومات المخزون
        /// </summary>
        public class ProductViewModelInSales
        {
            public int ProductId { get; set; }
            public string Barcode { get; set; }
            public string ProductName { get; set; }
            public decimal ReferencePrice { get; set; }
            public int MinimumStock { get; set; }
            public int CurrentStock { get; set; }
            public DateTime CreatedDate { get; set; }

            // ✅ إضافة الصورة
            private byte[] _productImage;
            private BitmapImage _imageSource;

            public byte[] ProductImage
            {
                get => _productImage;
                set
                {
                    _productImage = value;
                    LoadImageSource();
                }
            }

            public BitmapImage ImageSource
            {
                get => _imageSource;
                private set => _imageSource = value;
            }

            public bool HasImage => _productImage != null && _productImage.Length > 0;

            private void LoadImageSource()
            {
                if (_productImage == null || _productImage.Length == 0)
                {
                    _imageSource = null;
                    return;
                }

                try
                {
                    using (var ms = new System.IO.MemoryStream(_productImage))
                    {
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.StreamSource = ms;
                        bitmap.DecodePixelWidth = 50; // حجم صغير للأداء
                        bitmap.EndInit();
                        bitmap.Freeze();
                        _imageSource = bitmap;
                    }
                }
                catch
                {
                    _imageSource = null;
                }
            }

            public bool IsLowStock => CurrentStock <= MinimumStock;
            public bool IsOutOfStock => CurrentStock <= 0;
        }

        /// <summary>
        /// معلومات مخزون المنتج
        /// </summary>
        public class ProductStockInfo
        {
            public int ProductId { get; set; }
            public string ProductName { get; set; }
            public decimal ReferencePrice { get; set; }
            public int MinimumStock { get; set; }
            public int CurrentStock { get; set; }
            public bool IsLowStock { get; set; }
        }

        #endregion
    }
}
















//using System.Collections.Generic;
//using System.Data;
//using System.Linq;
//using System.Windows;
//using WarehouseSystem.Data;
//using WarehouseSystem.Models;

//namespace WarehouseSystem.Services
//{
//    public class SalesInvoiceService
//    {
//        private readonly DatabaseHelper _dbHelper;

//        public SalesInvoiceService()
//        {
//            _dbHelper = new DatabaseHelper();
//        }

//        #region فواتير البيع الأساسية

//        /// <summary>
//        /// الحصول على جميع فواتير البيع
//        /// </summary>
//        public List<SalesInvoice> GetAllSalesInvoices()
//        {
//            string query = @"
//                SELECT si.*, c.CustomerName 
//                FROM SalesInvoices si
//                INNER JOIN Customers c ON si.CustomerId = c.CustomerId
//                ORDER BY si.InvoiceDate DESC, si.CreatedDate DESC";

//            var dt = _dbHelper.ExecuteQuery(query);
//            return ConvertDataTableToSalesInvoices(dt);
//        }

//        /// <summary>
//        /// الحصول على فاتورة بيع محددة
//        /// </summary>
//        public SalesInvoice GetSalesInvoiceById(int invoiceId)
//        {
//            string query = @"
//                SELECT si.*, c.CustomerName 
//                FROM SalesInvoices si
//                INNER JOIN Customers c ON si.CustomerId = c.CustomerId
//                WHERE si.InvoiceId = @InvoiceId";

//            var parameters = new Dictionary<string, object>
//            {
//                { "@InvoiceId", invoiceId }
//            };

//            var dt = _dbHelper.ExecuteQuery(query, parameters);
//            var invoices = ConvertDataTableToSalesInvoices(dt);
//            return invoices.FirstOrDefault();
//        }

//        /// <summary>
//        /// إضافة فاتورة بيع جديدة
//        /// </summary>
//        public int AddSalesInvoice(SalesInvoice invoice, List<SalesInvoiceDetail> details)
//        {
//            // التحقق من عدم تكرار رقم الفاتورة
//            if (IsInvoiceNumberExists(invoice.InvoiceNumber))
//            {
//                throw new Exception("رقم الفاتورة موجود مسبقاً");
//            }

//            // التحقق من توفر الكميات في المخزون
//            ValidateStockAvailability(details);

//            // إدراج الفاتورة الأساسية
//            string insertInvoiceQuery = @"
//                INSERT INTO SalesInvoices (InvoiceNumber, CustomerId, InvoiceDate, TotalAmount, Notes)
//                OUTPUT INSERTED.InvoiceId
//                VALUES (@InvoiceNumber, @CustomerId, @InvoiceDate, @TotalAmount, @Notes)";

//            var invoiceParams = new Dictionary<string, object>
//            {
//                { "@InvoiceNumber", invoice.InvoiceNumber },
//                { "@CustomerId", invoice.CustomerId },
//                { "@InvoiceDate", invoice.InvoiceDate },
//                { "@TotalAmount", details.Sum(d => d.TotalPrice) },
//                { "@Notes", invoice.Notes ?? string.Empty }
//            };

//            int invoiceId = Convert.ToInt32(_dbHelper.ExecuteScalar(insertInvoiceQuery, invoiceParams));

//            // إدراج تفاصيل الفاتورة
//            foreach (var detail in details)
//            {
//                AddSalesInvoiceDetail(invoiceId, detail);

//                // تحديث المخزون (تقليل الكمية)
//                UpdateStockForSales(detail.ProductId, detail.Quantity, detail.UnitPrice, invoiceId);
//            }

//            return invoiceId;
//        }

//        /// <summary>
//        /// تعديل فاتورة بيع موجودة
//        /// </summary>
//        public void UpdateSalesInvoice(SalesInvoice invoice, List<SalesInvoiceDetail> details)
//        {
//            // الحصول على التفاصيل القديمة لعكس تأثيرها على المخزون
//            var oldDetails = GetSalesInvoiceDetails(invoice.InvoiceId);

//            // عكس تأثير الفاتورة القديمة على المخزون (إرجاع الكميات)
//            foreach (var oldDetail in oldDetails)
//            {
//                ReverseStockForSales(oldDetail.ProductId, oldDetail.Quantity, invoice.InvoiceId);
//            }

//            // التحقق من توفر الكميات الجديدة في المخزون
//            ValidateStockAvailability(details);

//            // تحديث الفاتورة الأساسية
//            string updateInvoiceQuery = @"
//                UPDATE SalesInvoices 
//                SET InvoiceNumber = @InvoiceNumber, 
//                    CustomerId = @CustomerId, 
//                    InvoiceDate = @InvoiceDate, 
//                    TotalAmount = @TotalAmount, 
//                    Notes = @Notes
//                WHERE InvoiceId = @InvoiceId";

//            var invoiceParams = new Dictionary<string, object>
//            {
//                { "@InvoiceId", invoice.InvoiceId },
//                { "@InvoiceNumber", invoice.InvoiceNumber },
//                { "@CustomerId", invoice.CustomerId },
//                { "@InvoiceDate", invoice.InvoiceDate },
//                { "@TotalAmount", details.Sum(d => d.TotalPrice) },
//                { "@Notes", invoice.Notes ?? string.Empty }
//            };

//            _dbHelper.ExecuteNonQuery(updateInvoiceQuery, invoiceParams);

//            // حذف التفاصيل القديمة
//            DeleteSalesInvoiceDetails(invoice.InvoiceId);

//            // إضافة التفاصيل الجديدة
//            foreach (var detail in details)
//            {
//                AddSalesInvoiceDetail(invoice.InvoiceId, detail);

//                // تحديث المخزون (تقليل الكمية)
//                UpdateStockForSales(detail.ProductId, detail.Quantity, detail.UnitPrice, invoice.InvoiceId);
//            }
//        }

//        /// <summary>
//        /// حذف فاتورة بيع
//        /// </summary>
//        public void DeleteSalesInvoice(int invoiceId)
//        {
//            // الحصول على تفاصيل الفاتورة لعكس تأثيرها على المخزون
//            var details = GetSalesInvoiceDetails(invoiceId);

//            // عكس تأثير الفاتورة على المخزون (إرجاع الكميات)
//            foreach (var detail in details)
//            {
//                ReverseStockForSales(detail.ProductId, detail.Quantity, invoiceId);
//            }

//            // حذف الفاتورة (سيتم حذف التفاصيل تلقائياً بسبب CASCADE)
//            string deleteQuery = "DELETE FROM SalesInvoices WHERE InvoiceId = @InvoiceId";
//            var parameters = new Dictionary<string, object>
//            {
//                { "@InvoiceId", invoiceId }
//            };

//            _dbHelper.ExecuteNonQuery(deleteQuery, parameters);
//        }

//        #endregion

//        #region تفاصيل فواتير البيع

//        /// <summary>
//        /// الحصول على تفاصيل فاتورة بيع
//        /// </summary>
//        public List<SalesInvoiceDetail> GetSalesInvoiceDetails(int invoiceId)
//        {
//            string query = @"
//                SELECT sid.*, p.ProductName, p.Barcode
//                FROM SalesInvoiceDetails sid
//                INNER JOIN Products p ON sid.ProductId = p.ProductId
//                WHERE sid.InvoiceId = @InvoiceId
//                ORDER BY sid.DetailId";

//            var parameters = new Dictionary<string, object>
//            {
//                { "@InvoiceId", invoiceId }
//            };

//            var dt = _dbHelper.ExecuteQuery(query, parameters);
//            return ConvertDataTableToSalesDetails(dt);
//        }

//        /// <summary>
//        /// إضافة تفصيلة فاتورة بيع
//        /// </summary>
//        private void AddSalesInvoiceDetail(int invoiceId, SalesInvoiceDetail detail)
//        {
//            string query = @"
//                INSERT INTO SalesInvoiceDetails (InvoiceId, ProductId, Quantity, UnitPrice)
//                VALUES (@InvoiceId, @ProductId, @Quantity, @UnitPrice)";

//            var parameters = new Dictionary<string, object>
//            {
//                { "@InvoiceId", invoiceId },
//                { "@ProductId", detail.ProductId },
//                { "@Quantity", detail.Quantity },
//                { "@UnitPrice", detail.UnitPrice }
//            };

//            _dbHelper.ExecuteNonQuery(query, parameters);
//        }

//        /// <summary>
//        /// حذف تفاصيل فاتورة بيع
//        /// </summary>
//        private void DeleteSalesInvoiceDetails(int invoiceId)
//        {
//            string query = "DELETE FROM SalesInvoiceDetails WHERE InvoiceId = @InvoiceId";
//            var parameters = new Dictionary<string, object>
//            {
//                { "@InvoiceId", invoiceId }
//            };

//            _dbHelper.ExecuteNonQuery(query, parameters);
//        }

//        #endregion

//        #region إدارة المخزون

//        /// <summary>
//        /// التحقق من توفر الكميات في المخزون قبل البيع
//        /// </summary>
//        private void ValidateStockAvailability(List<SalesInvoiceDetail> details)
//        {
//            foreach (var detail in details)
//            {
//                int availableStock = GetProductAvailableStock(detail.ProductId);
//                if (availableStock < detail.Quantity)
//                {
//                    string productName = GetProductName(detail.ProductId);
//                    throw new Exception($"الكمية المطلوبة للمنتج '{productName}' غير متوفرة في المخزون.\nالمتوفر: {availableStock}، المطلوب: {detail.Quantity}");
//                }
//            }
//        }

//        /// <summary>
//        /// الحصول على الكمية المتاحة للمنتج في المخزون
//        /// </summary>
//        public int GetProductAvailableStock(int productId)
//        {
//            string query = @"
//        SELECT ISNULL(SUM(RemainingQuantity), 0) as CurrentStock
//        FROM StockMovements
//        WHERE ProductId = @ProductId AND MovementType = 'IN' AND RemainingQuantity > 0";

//            var parameters = new Dictionary<string, object>
//    {
//        { "@ProductId", productId }
//    };

//            var result = _dbHelper.ExecuteScalar(query, parameters);
//            return Convert.ToInt32(result ?? 0);
//        }


//        /// <summary>
//        /// تحديث المخزون عند البيع (تقليل الكمية)
//        /// </summary>
//        private void UpdateStockForSales(int productId, int quantity, decimal unitPrice, int invoiceId)
//        {
//            // إضافة حركة خروج للمخزون
//            string insertMovementQuery = @"
//                INSERT INTO StockMovements (ProductId, MovementType, Quantity, UnitCost, RemainingQuantity, ReferenceId, ReferenceType)
//                VALUES (@ProductId, 'OUT', @Quantity, @UnitCost, 0, @ReferenceId, 'SALES')";

//            var parameters = new Dictionary<string, object>
//            {
//                { "@ProductId", productId },
//                { "@Quantity", quantity },
//                { "@UnitCost", unitPrice },
//                { "@ReferenceId", invoiceId }
//            };

//            _dbHelper.ExecuteNonQuery(insertMovementQuery, parameters);

//            // تحديث الكميات المتبقية في حركات الدخول (FIFO - أول داخل أول خارج)
//            UpdateRemainingQuantitiesForSales(productId, quantity);
//        }

//        /// <summary>
//        /// تحديث الكميات المتبقية في حركات الدخول باستخدام FIFO
//        /// </summary>
//        private void UpdateRemainingQuantitiesForSales(int productId, int soldQuantity)
//        {
//            // الحصول على حركات الدخول مرتبة بالتاريخ (FIFO)
//            string getInMovementsQuery = @"
//                SELECT MovementId, RemainingQuantity
//                FROM StockMovements
//                WHERE ProductId = @ProductId 
//                  AND MovementType = 'IN' 
//                  AND RemainingQuantity > 0
//                ORDER BY MovementDate, MovementId";

//            var parameters = new Dictionary<string, object>
//            {
//                { "@ProductId", productId }
//            };

//            var dt = _dbHelper.ExecuteQuery(getInMovementsQuery, parameters);

//            int remainingToDeduct = soldQuantity;

//            foreach (DataRow row in dt.Rows)
//            {
//                if (remainingToDeduct <= 0) break;

//                int movementId = Convert.ToInt32(row["MovementId"]);
//                int currentRemaining = Convert.ToInt32(row["RemainingQuantity"]);

//                int deductAmount = Math.Min(remainingToDeduct, currentRemaining);
//                int newRemaining = currentRemaining - deductAmount;

//                // تحديث الكمية المتبقية
//                string updateQuery = @"
//                    UPDATE StockMovements 
//                    SET RemainingQuantity = @NewRemaining
//                    WHERE MovementId = @MovementId";

//                var updateParams = new Dictionary<string, object>
//                {
//                    { "@NewRemaining", newRemaining },
//                    { "@MovementId", movementId }
//                };

//                _dbHelper.ExecuteNonQuery(updateQuery, updateParams);

//                remainingToDeduct -= deductAmount;
//            }
//        }

//        /// <summary>
//        /// عكس تأثير المخزون عند تعديل أو حذف فاتورة بيع (إرجاع الكميات)
//        /// </summary>
//        private void ReverseStockForSales(int productId, int quantity, int invoiceId)
//        {
//            // أولاً: استرداد الكميات للحركات الداخلة
//            RestoreQuantitiesToInMovements(productId, quantity);

//            // ثانياً: حذف حركة الخروج
//            string findMovementQuery = @"
//        SELECT MovementId FROM StockMovements 
//        WHERE ProductId = @ProductId AND ReferenceId = @ReferenceId AND ReferenceType = 'SALES' AND MovementType = 'OUT'";

//            var findParams = new Dictionary<string, object>
//    {
//        { "@ProductId", productId },
//        { "@ReferenceId", invoiceId }
//    };

//            var movementId = _dbHelper.ExecuteScalar(findMovementQuery, findParams);

//            if (movementId != null && movementId != DBNull.Value)
//            {
//                // حذف حركة المخزون
//                string deleteQuery = "DELETE FROM StockMovements WHERE MovementId = @MovementId";
//                var deleteParams = new Dictionary<string, object>
//        {
//            { "@MovementId", movementId }
//        };

//                _dbHelper.ExecuteNonQuery(deleteQuery, deleteParams);
//            }
//        }

//        /// <summary>
//        /// إعادة الكميات إلى حركات الدخول
//        /// </summary>
//        private void RestoreQuantitiesToInMovements(int productId, int quantityToRestore)
//        {
//            // الحصول على حركات الدخول مرتبة بالتاريخ العكسي (آخر داخل أول راجع)
//            string getInMovementsQuery = @"
//                SELECT MovementId, Quantity, RemainingQuantity
//                FROM StockMovements
//                WHERE ProductId = @ProductId 
//                  AND MovementType = 'IN'
//                ORDER BY MovementDate DESC, MovementId DESC";

//            var parameters = new Dictionary<string, object>
//            {
//                { "@ProductId", productId }
//            };

//            var dt = _dbHelper.ExecuteQuery(getInMovementsQuery, parameters);

//            int remainingToRestore = quantityToRestore;

//            foreach (DataRow row in dt.Rows)
//            {
//                if (remainingToRestore <= 0) break;

//                int movementId = Convert.ToInt32(row["MovementId"]);
//                int totalQuantity = Convert.ToInt32(row["Quantity"]);
//                int currentRemaining = Convert.ToInt32(row["RemainingQuantity"]);

//                int maxCanRestore = totalQuantity - currentRemaining;
//                int restoreAmount = Math.Min(remainingToRestore, maxCanRestore);

//                if (restoreAmount > 0)
//                {
//                    int newRemaining = currentRemaining + restoreAmount;

//                    // تحديث الكمية المتبقية
//                    string updateQuery = @"
//                        UPDATE StockMovements 
//                        SET RemainingQuantity = @NewRemaining
//                        WHERE MovementId = @MovementId";

//                    var updateParams = new Dictionary<string, object>
//                    {
//                        { "@NewRemaining", newRemaining },
//                        { "@MovementId", movementId }
//                    };

//                    _dbHelper.ExecuteNonQuery(updateQuery, updateParams);

//                    remainingToRestore -= restoreAmount;
//                }
//            }
//        }

//        #endregion

//        #region الدوال المساعدة

//        /// <summary>
//        /// التحقق من وجود رقم فاتورة
//        /// </summary>
//        private bool IsInvoiceNumberExists(string invoiceNumber)
//        {
//            string query = "SELECT COUNT(*) FROM SalesInvoices WHERE InvoiceNumber = @InvoiceNumber";
//            var parameters = new Dictionary<string, object>
//            {
//                { "@InvoiceNumber", invoiceNumber }
//            };

//            int count = Convert.ToInt32(_dbHelper.ExecuteScalar(query, parameters));
//            return count > 0;
//        }

//        /// <summary>
//        /// الحصول على اسم المنتج
//        /// </summary>
//        private string GetProductName(int productId)
//        {
//            string query = "SELECT ProductName FROM Products WHERE ProductId = @ProductId";
//            var parameters = new Dictionary<string, object>
//            {
//                { "@ProductId", productId }
//            };

//            var result = _dbHelper.ExecuteScalar(query, parameters);
//            return result?.ToString() ?? "منتج غير معروف";
//        }

//        /// <summary>
//        /// تحويل DataTable إلى قائمة فواتير البيع
//        /// </summary>
//        private List<SalesInvoice> ConvertDataTableToSalesInvoices(DataTable dt)
//        {
//            var invoices = new List<SalesInvoice>();

//            foreach (DataRow row in dt.Rows)
//            {
//                invoices.Add(new SalesInvoice
//                {
//                    InvoiceId = Convert.ToInt32(row["InvoiceId"]),
//                    InvoiceNumber = row["InvoiceNumber"].ToString(),
//                    CustomerId = Convert.ToInt32(row["CustomerId"]),
//                    CustomerName = row["CustomerName"].ToString(),
//                    InvoiceDate = Convert.ToDateTime(row["InvoiceDate"]),
//                    TotalAmount = Convert.ToDecimal(row["TotalAmount"]),
//                    Notes = row["Notes"].ToString(),
//                    CreatedDate = Convert.ToDateTime(row["CreatedDate"])
//                });
//            }

//            return invoices;
//        }

//        /// <summary>
//        /// تحويل DataTable إلى قائمة تفاصيل فواتير البيع
//        /// </summary>
//        private List<SalesInvoiceDetail> ConvertDataTableToSalesDetails(DataTable dt)
//        {
//            var details = new List<SalesInvoiceDetail>();

//            foreach (DataRow row in dt.Rows)
//            {
//                details.Add(new SalesInvoiceDetail
//                {
//                    DetailId = Convert.ToInt32(row["DetailId"]),
//                    InvoiceId = Convert.ToInt32(row["InvoiceId"]),
//                    ProductId = Convert.ToInt32(row["ProductId"]),
//                    ProductName = row["ProductName"].ToString(),
//                    Barcode = row["Barcode"].ToString(),
//                    Quantity = Convert.ToInt32(row["Quantity"]),
//                    UnitPrice = Convert.ToDecimal(row["UnitPrice"]),
//                    TotalPrice = Convert.ToDecimal(row["TotalPrice"])
//                });
//            }

//            return details;
//        }

//        /// <summary>
//        /// توليد رقم فاتورة تلقائي
//        /// </summary>
//        public string GenerateInvoiceNumber()
//        {
//            string query = @"
//                SELECT ISNULL(MAX(CAST(SUBSTRING(InvoiceNumber, 4, LEN(InvoiceNumber)-3) AS INT)), 0) + 1
//                FROM SalesInvoices 
//                WHERE InvoiceNumber LIKE 'SAL%' AND ISNUMERIC(SUBSTRING(InvoiceNumber, 4, LEN(InvoiceNumber)-3)) = 1";

//            var nextNumber = Convert.ToInt32(_dbHelper.ExecuteScalar(query));
//            return $"SAL{nextNumber:D6}"; // مثل SAL000001
//        }

//        /// <summary>
//        /// الحصول على تفاصيل المخزون للمنتج (للعرض في الواجهة)
//        /// </summary>
//        public ProductStockInfo GetProductStockInfo(int productId)
//        {
//            string query = @"
//        SELECT 
//            p.ProductName,
//            p.Barcode,
//            p.ReferencePrice,
//            p.MinimumStock,
//            ISNULL(SUM(sm.RemainingQuantity), 0) as CurrentStock
//        FROM Products p
//        LEFT JOIN StockMovements sm ON p.ProductId = sm.ProductId 
//            AND sm.MovementType = 'IN' AND sm.RemainingQuantity > 0
//        WHERE p.ProductId = @ProductId
//        GROUP BY p.ProductId, p.ProductName, p.Barcode, p.ReferencePrice, p.MinimumStock";

//            var parameters = new Dictionary<string, object>
//    {
//        { "@ProductId", productId }
//    };

//            var dt = _dbHelper.ExecuteQuery(query, parameters);

//            if (dt.Rows.Count > 0)
//            {
//                var row = dt.Rows[0];
//                return new ProductStockInfo
//                {
//                    ProductId = productId,
//                    ProductName = row["ProductName"].ToString(),
//                    Barcode = row["Barcode"].ToString(),
//                    ReferencePrice = Convert.ToDecimal(row["ReferencePrice"]),
//                    MinimumStock = Convert.ToInt32(row["MinimumStock"]),
//                    CurrentStock = Convert.ToInt32(row["CurrentStock"])
//                };
//            }

//            return null;
//        }
//        public void FixExistingStockData()
//        {
//            try
//            {
//                // الحصول على جميع المنتجات
//                string getProductsQuery = "SELECT ProductId FROM Products";
//                var dt = _dbHelper.ExecuteQuery(getProductsQuery);

//                foreach (DataRow row in dt.Rows)
//                {
//                    int productId = Convert.ToInt32(row["ProductId"]);

//                    // إعادة تعيين جميع RemainingQuantity للحركات الداخلة
//                    string resetQuery = @"
//                UPDATE StockMovements 
//                SET RemainingQuantity = Quantity 
//                WHERE ProductId = @ProductId AND MovementType = 'IN'";

//                    var resetParams = new Dictionary<string, object>
//            {
//                { "@ProductId", productId }
//            };

//                    _dbHelper.ExecuteNonQuery(resetQuery, resetParams);

//                    // الحصول على جميع حركات البيع لهذا المنتج
//                    string getSalesQuery = @"
//                SELECT ReferenceId, SUM(Quantity) as TotalSold
//                FROM StockMovements 
//                WHERE ProductId = @ProductId AND MovementType = 'OUT' AND ReferenceType = 'SALES'
//                GROUP BY ReferenceId
//                ORDER BY MIN(MovementDate)";

//                    var salesDt = _dbHelper.ExecuteQuery(getSalesQuery, resetParams);

//                    // إعادة تطبيق خصم الكميات بنظام FIFO
//                    foreach (DataRow salesRow in salesDt.Rows)
//                    {
//                        int soldQuantity = Convert.ToInt32(salesRow["TotalSold"]);
//                        UpdateRemainingQuantitiesForSales(productId, soldQuantity);
//                    }
//                }

//                MessageBox.Show("تم تصحيح بيانات المخزون بنجاح!", "نجح",
//                    MessageBoxButton.OK, MessageBoxImage.Information);
//            }
//            catch (Exception ex)
//            {
//                MessageBox.Show($"خطأ في تصحيح البيانات: {ex.Message}", "خطأ",
//                    MessageBoxButton.OK, MessageBoxImage.Error);
//            }
//        }
//        #endregion
//    }

//    /// <summary>
//    /// معلومات مخزون المنتج للعرض
//    /// </summary>
//    public class ProductStockInfo
//    {
//        public int ProductId { get; set; }
//        public string ProductName { get; set; }
//        public string Barcode { get; set; }
//        public decimal ReferencePrice { get; set; }
//        public int MinimumStock { get; set; }
//        public int CurrentStock { get; set; }
//        public bool IsLowStock => CurrentStock <= MinimumStock;
//    }
//}