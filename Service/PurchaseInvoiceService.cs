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
    public class PurchaseInvoiceService
    {
        private readonly DatabaseHelper _dbHelper;

        public PurchaseInvoiceService()
        {
            _dbHelper = new DatabaseHelper();
        }

        #region فواتير الشراء الأساسية

        /// <summary>
        /// الحصول على جميع فواتير الشراء
        /// </summary>
        public List<PurchaseInvoice> GetAllPurchaseInvoices()
        {
            string query = @"
                SELECT pi.*, s.SupplierName 
                FROM PurchaseInvoices pi
                INNER JOIN Suppliers s ON pi.SupplierId = s.SupplierId
                ORDER BY pi.InvoiceDate DESC, pi.CreatedDate DESC";

            var dt = _dbHelper.ExecuteQuery(query);
            return ConvertDataTableToPurchaseInvoices(dt);
        }
        /// <summary>
        /// الحصول على تفاصيل فاتورة شراء مع الصور
        /// </summary>
        public List<PurchaseInvoiceDetail> GetPurchaseInvoiceDetailsWithImages(int invoiceId)
        {
            string query = @"
        SELECT 
            pid.DetailId,
            pid.InvoiceId,
            pid.ProductId,
            pid.Quantity,
            pid.UnitPrice,
            pid.TotalPrice,
            p.ProductName, 
            p.Barcode,
            p.ProductImage -- ✅ إضافة الصورة
        FROM PurchaseInvoiceDetails pid
        INNER JOIN Products p ON pid.ProductId = p.ProductId
        WHERE pid.InvoiceId = @InvoiceId
        ORDER BY pid.DetailId";

            var parameters = new Dictionary<string, object>
    {
        { "@InvoiceId", invoiceId }
    };

            var dt = _dbHelper.ExecuteQuery(query, parameters);
            return ConvertDataTableToPurchaseDetailsWithImages(dt);
        }

        /// <summary>
        /// تحويل DataTable إلى قائمة تفاصيل فواتير الشراء مع الصور
        /// </summary>
        private List<PurchaseInvoiceDetail> ConvertDataTableToPurchaseDetailsWithImages(DataTable dt)
        {
            var details = new List<PurchaseInvoiceDetail>();

            foreach (DataRow row in dt.Rows)
            {
                details.Add(new PurchaseInvoiceDetail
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
        /// الحصول على فاتورة شراء محددة
        /// </summary>
        public PurchaseInvoice GetPurchaseInvoiceById(int invoiceId)
        {
            string query = @"
                SELECT pi.*, s.SupplierName 
                FROM PurchaseInvoices pi
                INNER JOIN Suppliers s ON pi.SupplierId = s.SupplierId
                WHERE pi.InvoiceId = @InvoiceId";

            var parameters = new Dictionary<string, object>
            {
                { "@InvoiceId", invoiceId }
            };

            var dt = _dbHelper.ExecuteQuery(query, parameters);
            var invoices = ConvertDataTableToPurchaseInvoices(dt);
            return invoices.FirstOrDefault();
        }

        /// <summary>
        /// إضافة فاتورة شراء جديدة
        /// </summary>
        public int AddPurchaseInvoice(PurchaseInvoice invoice, List<PurchaseInvoiceDetail> details)
        {
            // التحقق من عدم تكرار رقم الفاتورة
            if (IsInvoiceNumberExists(invoice.InvoiceNumber))
            {
                throw new Exception("رقم الفاتورة موجود مسبقاً");
            }

            // إدراج الفاتورة الأساسية
            string insertInvoiceQuery = @"
                INSERT INTO PurchaseInvoices (InvoiceNumber, SupplierId, InvoiceDate, TotalAmount, Notes)
                OUTPUT INSERTED.InvoiceId
                VALUES (@InvoiceNumber, @SupplierId, @InvoiceDate, @TotalAmount, @Notes)";

            var invoiceParams = new Dictionary<string, object>
            {
                { "@InvoiceNumber", invoice.InvoiceNumber },
                { "@SupplierId", invoice.SupplierId },
                { "@InvoiceDate", invoice.InvoiceDate },
                { "@TotalAmount", details.Sum(d => d.TotalPrice) },
                { "@Notes", invoice.Notes ?? string.Empty }
            };

            int invoiceId = Convert.ToInt32(_dbHelper.ExecuteScalar(insertInvoiceQuery, invoiceParams));

            // إدراج تفاصيل الفاتورة
            foreach (var detail in details)
            {
                AddPurchaseInvoiceDetail(invoiceId, detail);

                // تحديث المخزون
                UpdateStockForPurchase(detail.ProductId, detail.Quantity, detail.UnitPrice, invoiceId);

                // تحديث السعر المرجعي للمنتج
                UpdateProductReferencePrice(detail.ProductId);
            }

            return invoiceId;
        }

        /// <summary>
        /// تعديل فاتورة شراء موجودة
        /// </summary>
        public void UpdatePurchaseInvoice(PurchaseInvoice invoice, List<PurchaseInvoiceDetail> details)
        {
            // الحصول على التفاصيل القديمة لعكس تأثيرها على المخزون
            var oldDetails = GetPurchaseInvoiceDetails(invoice.InvoiceId);

            // عكس تأثير الفاتورة القديمة على المخزون
            foreach (var oldDetail in oldDetails)
            {
                ReverseStockForPurchase(oldDetail.ProductId, oldDetail.Quantity, invoice.InvoiceId);
            }

            // تحديث الفاتورة الأساسية
            string updateInvoiceQuery = @"
                UPDATE PurchaseInvoices 
                SET InvoiceNumber = @InvoiceNumber, 
                    SupplierId = @SupplierId, 
                    InvoiceDate = @InvoiceDate, 
                    TotalAmount = @TotalAmount, 
                    Notes = @Notes
                WHERE InvoiceId = @InvoiceId";

            var invoiceParams = new Dictionary<string, object>
            {
                { "@InvoiceId", invoice.InvoiceId },
                { "@InvoiceNumber", invoice.InvoiceNumber },
                { "@SupplierId", invoice.SupplierId },
                { "@InvoiceDate", invoice.InvoiceDate },
                { "@TotalAmount", details.Sum(d => d.TotalPrice) },
                { "@Notes", invoice.Notes ?? string.Empty }
            };

            _dbHelper.ExecuteNonQuery(updateInvoiceQuery, invoiceParams);

            // حذف التفاصيل القديمة
            DeletePurchaseInvoiceDetails(invoice.InvoiceId);

            // إضافة التفاصيل الجديدة
            foreach (var detail in details)
            {
                AddPurchaseInvoiceDetail(invoice.InvoiceId, detail);

                // تحديث المخزون
                UpdateStockForPurchase(detail.ProductId, detail.Quantity, detail.UnitPrice, invoice.InvoiceId);

                // تحديث السعر المرجعي
                UpdateProductReferencePrice(detail.ProductId);
            }
        }

        /// <summary>
        /// حذف فاتورة شراء
        /// </summary>
        public void DeletePurchaseInvoice(int invoiceId)
        {
            // الحصول على تفاصيل الفاتورة لعكس تأثيرها على المخزون
            var details = GetPurchaseInvoiceDetails(invoiceId);

            // عكس تأثير الفاتورة على المخزون
            foreach (var detail in details)
            {
                ReverseStockForPurchase(detail.ProductId, detail.Quantity, invoiceId);
                UpdateProductReferencePrice(detail.ProductId);
            }

            // حذف الفاتورة (سيتم حذف التفاصيل تلقائياً بسبب CASCADE)
            string deleteQuery = "DELETE FROM PurchaseInvoices WHERE InvoiceId = @InvoiceId";
            var parameters = new Dictionary<string, object>
            {
                { "@InvoiceId", invoiceId }
            };

            _dbHelper.ExecuteNonQuery(deleteQuery, parameters);
        }

        #endregion

        #region تفاصيل فواتير الشراء

        /// <summary>
        /// الحصول على تفاصيل فاتورة شراء
        /// </summary>
        public List<PurchaseInvoiceDetail> GetPurchaseInvoiceDetails(int invoiceId)
        {
            string query = @"
                SELECT pid.*, p.ProductName, p.Barcode
                FROM PurchaseInvoiceDetails pid
                INNER JOIN Products p ON pid.ProductId = p.ProductId
                WHERE pid.InvoiceId = @InvoiceId
                ORDER BY pid.DetailId";

            var parameters = new Dictionary<string, object>
            {
                { "@InvoiceId", invoiceId }
            };

            var dt = _dbHelper.ExecuteQuery(query, parameters);
            return ConvertDataTableToPurchaseDetails(dt);
        }

        /// <summary>
        /// إضافة تفصيلة فاتورة شراء
        /// </summary>
        private void AddPurchaseInvoiceDetail(int invoiceId, PurchaseInvoiceDetail detail)
        {
            string query = @"
                INSERT INTO PurchaseInvoiceDetails (InvoiceId, ProductId, Quantity, UnitPrice)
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
        /// حذف تفاصيل فاتورة شراء
        /// </summary>
        private void DeletePurchaseInvoiceDetails(int invoiceId)
        {
            string query = "DELETE FROM PurchaseInvoiceDetails WHERE InvoiceId = @InvoiceId";
            var parameters = new Dictionary<string, object>
            {
                { "@InvoiceId", invoiceId }
            };

            _dbHelper.ExecuteNonQuery(query, parameters);
        }

        #endregion

        #region إدارة المخزون

        /// <summary>
        /// تحديث المخزون عند الشراء
        /// </summary>
        private void UpdateStockForPurchase(int productId, int quantity, decimal unitCost, int invoiceId)
        {
            string query = @"
                INSERT INTO StockMovements (ProductId, MovementType, Quantity, UnitCost, RemainingQuantity, ReferenceId, ReferenceType)
                VALUES (@ProductId, 'IN', @Quantity, @UnitCost, @Quantity, @ReferenceId, 'PURCHASE')";

            var parameters = new Dictionary<string, object>
            {
                { "@ProductId", productId },
                { "@Quantity", quantity },
                { "@UnitCost", unitCost },
                { "@ReferenceId", invoiceId }
            };

            _dbHelper.ExecuteNonQuery(query, parameters);
        }

        /// <summary>
        /// عكس تأثير المخزون عند تعديل أو حذف فاتورة شراء
        /// </summary>
        private void ReverseStockForPurchase(int productId, int quantity, int invoiceId)
        {
            // البحث عن حركة المخزون المرتبطة بهذه الفاتورة
            string findMovementQuery = @"
                SELECT MovementId FROM StockMovements 
                WHERE ProductId = @ProductId AND ReferenceId = @ReferenceId AND ReferenceType = 'PURCHASE' AND MovementType = 'IN'";

            var findParams = new Dictionary<string, object>
            {
                { "@ProductId", productId },
                { "@ReferenceId", invoiceId }
            };

            var movementId = _dbHelper.ExecuteScalar(findMovementQuery, findParams);

            if (movementId != null && movementId != DBNull.Value)
            {
                // حذف حركة المخزون
                string deleteQuery = "DELETE FROM StockMovements WHERE MovementId = @MovementId";
                var deleteParams = new Dictionary<string, object>
                {
                    { "@MovementId", movementId }
                };

                _dbHelper.ExecuteNonQuery(deleteQuery, deleteParams);
            }
        }

        /// <summary>
        /// تحديث السعر المرجعي للمنتج بناءً على المتوسط المرجح
        /// </summary>
        private void UpdateProductReferencePrice(int productId)
        {
            string query = @"
                UPDATE Products 
                SET ReferencePrice = (
                    SELECT 
                        CASE 
                            WHEN SUM(RemainingQuantity) > 0 
                            THEN SUM(UnitCost * RemainingQuantity) / SUM(RemainingQuantity)
                            ELSE ReferencePrice
                        END
                    FROM StockMovements 
                    WHERE ProductId = @ProductId AND MovementType = 'IN' AND RemainingQuantity > 0
                )
                WHERE ProductId = @ProductId";

            var parameters = new Dictionary<string, object>
            {
                { "@ProductId", productId }
            };

            _dbHelper.ExecuteNonQuery(query, parameters);
        }

        #endregion

        #region الدوال المساعدة

        /// <summary>
        /// التحقق من وجود رقم فاتورة
        /// </summary>
        private bool IsInvoiceNumberExists(string invoiceNumber)
        {
            string query = "SELECT COUNT(*) FROM PurchaseInvoices WHERE InvoiceNumber = @InvoiceNumber";
            var parameters = new Dictionary<string, object>
            {
                { "@InvoiceNumber", invoiceNumber }
            };

            int count = Convert.ToInt32(_dbHelper.ExecuteScalar(query, parameters));
            return count > 0;
        }

        /// <summary>
        /// تحويل DataTable إلى قائمة فواتير الشراء
        /// </summary>
        private List<PurchaseInvoice> ConvertDataTableToPurchaseInvoices(DataTable dt)
        {
            var invoices = new List<PurchaseInvoice>();

            foreach (DataRow row in dt.Rows)
            {
                invoices.Add(new PurchaseInvoice
                {
                    InvoiceId = Convert.ToInt32(row["InvoiceId"]),
                    InvoiceNumber = row["InvoiceNumber"].ToString(),
                    SupplierId = Convert.ToInt32(row["SupplierId"]),
                    SupplierName = row["SupplierName"].ToString(),
                    InvoiceDate = Convert.ToDateTime(row["InvoiceDate"]),
                    TotalAmount = Convert.ToDecimal(row["TotalAmount"]),
                    Notes = row["Notes"].ToString(),
                    CreatedDate = Convert.ToDateTime(row["CreatedDate"])
                });
            }

            return invoices;
        }

        /// <summary>
        /// تحويل DataTable إلى قائمة تفاصيل فواتير الشراء
        /// </summary>
        private List<PurchaseInvoiceDetail> ConvertDataTableToPurchaseDetails(DataTable dt)
        {
            var details = new List<PurchaseInvoiceDetail>();

            foreach (DataRow row in dt.Rows)
            {
                details.Add(new PurchaseInvoiceDetail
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
                SELECT ISNULL(MAX(CAST(SUBSTRING(InvoiceNumber, 4, LEN(InvoiceNumber)-3) AS INT)), 0) + 1
                FROM PurchaseInvoices 
                WHERE InvoiceNumber LIKE 'PUR%' AND ISNUMERIC(SUBSTRING(InvoiceNumber, 4, LEN(InvoiceNumber)-3)) = 1";

            var nextNumber = Convert.ToInt32(_dbHelper.ExecuteScalar(query));
            return $"PUR{nextNumber:D6}"; // مثل PUR000001
        }

        #endregion

        public  List<PurchaseInvoiceDetail> ReadPurchaseInvoiceDetailsFromExcel(string filePath)
        {
            var details = new List<PurchaseInvoiceDetail>();

            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (var package = new ExcelPackage(new FileInfo(filePath)))
            {
                var worksheet = package.Workbook.Worksheets[0];
                int rowCount = worksheet.Dimension.Rows;

                for (int row = 2; row <= rowCount; row++) // Assuming headers in row 1
                {
                    string barcode = worksheet.Cells[row, 1].Text?.Trim();
                    if (string.IsNullOrEmpty(barcode)) continue;

                    int quantity = int.Parse(worksheet.Cells[row, 2].Text);
                    decimal unitPrice = decimal.Parse(worksheet.Cells[row, 3].Text);

                    details.Add(new PurchaseInvoiceDetail
                    {
                        Barcode = barcode,
                        Quantity = quantity,
                        UnitPrice = unitPrice
                    });
                }
            }

            return details;
        }


        public List<ProductViewModelInPurchase> LoadProducts()
        {
            var allProducts = new List<ProductViewModelInPurchase>();
            try
            {
                string query = @"
           SELECT 
                p.ProductId,
                p.ProductName,
                p.Barcode,
                p.ReferencePrice,
                p.CreatedDate,
                p.ProductImage, -- ✅ إضافة الصورة
                ISNULL(SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity ELSE 0 END), 0) -
                ISNULL(SUM(CASE WHEN sm.MovementType = 'OUT' THEN sm.Quantity ELSE 0 END), 0) 
                AS CurrentStock,
                   CASE 
                       WHEN SUM(sm.Quantity) > 0 
                       THEN SUM(sm.Quantity * sm.UnitCost) / SUM(sm.Quantity)
                       ELSE 0 
                   END as AverageCost
            FROM 
                Products p
            LEFT JOIN 
                StockMovements sm ON p.ProductId = sm.ProductId
            GROUP BY 
                p.ProductId, p.ProductName, p.Barcode, p.ReferencePrice, p.CreatedDate, p.ProductImage
            ORDER BY 
                p.ProductName";

                DataTable dt = _dbHelper.ExecuteQuery(query);

                foreach (DataRow row in dt.Rows)
                {
                    allProducts.Add(new ProductViewModelInPurchase
                    {
                        ProductId = Convert.ToInt32(row["ProductId"]),
                        Barcode = row["Barcode"].ToString(),
                        ProductName = row["ProductName"].ToString(),
                        ReferencePrice = Convert.ToDecimal(row["ReferencePrice"]),
                        CurrentStock = Convert.ToInt32(row["CurrentStock"]),
                        //AverageCost = Convert.ToDecimal(row["AverageCost"]),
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
        public class ProductViewModelInPurchase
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

    }
}