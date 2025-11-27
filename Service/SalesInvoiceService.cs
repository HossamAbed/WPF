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
using static WarehouseSystem.Services.PurchaseInvoiceService;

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
                      p.ImagePath -- ✅ تعديل هنا بدل ProductImage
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
                    ImagePath = row["ImagePath"] is DBNull ? null : row["ImagePath"].ToString() // ✅ تعديل هنا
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

            try
            {
                using (var package = new ExcelPackage(new FileInfo(filePath)))
                {
                    var worksheet = package.Workbook.Worksheets[0];
                    int rowCount = worksheet.Dimension?.Rows ?? 0;

                    if (rowCount == 0)
                    {
                        throw new Exception("الملف فارغ");
                    }

                    // ==================== البحث عن صف العناوين ====================
                    int headerRow = FindHeaderRow(worksheet, rowCount);
                    
                    if (headerRow == -1)
                    {
                        throw new Exception("لم يتم العثور على عناوين الأعمدة في الملف");
                    }

                    // ==================== تحديد مواقع الأعمدة ====================
                    var columnMapping = GetColumnMapping(worksheet, headerRow);

                    if (!columnMapping.ContainsKey("barcode") || !columnMapping.ContainsKey("quantity"))
                    {
                        throw new Exception("يجب أن يحتوي الملف على عمود الباركود والكمية على الأقل");
                    }

                    // ==================== قراءة البيانات ====================
                    for (int row = headerRow + 1; row <= rowCount; row++)
                    {
                        try
                        {
                            // قراءة الباركود
                            string barcode = GetCellValue(worksheet, row, columnMapping["barcode"]);
                            
                            // تخطي الصفوف الفارغة أو صف الإجمالي
                            if (string.IsNullOrWhiteSpace(barcode) || 
                                barcode.Contains("إجمالي") || 
                                barcode.Contains("الإجمالي"))
                            {
                                continue;
                            }

                            // قراءة الكمية
                            int quantity = 0;
                            if (columnMapping.ContainsKey("quantity"))
                            {
                                string quantityText = GetCellValue(worksheet, row, columnMapping["quantity"]);
                                if (!int.TryParse(quantityText, out quantity) || quantity <= 0)
                                {
                                    continue; // تخطي الصفوف التي لا تحتوي على كمية صحيحة
                                }
                            }

                            // قراءة السعر
                            decimal unitPrice = 0;
                            if (columnMapping.ContainsKey("price"))
                            {
                                string priceText = GetCellValue(worksheet, row, columnMapping["price"]);
                                decimal.TryParse(priceText, out unitPrice);
                            }

                            // قراءة اسم المنتج (اختياري)
                            string productName = null;
                            if (columnMapping.ContainsKey("product"))
                            {
                                productName = GetCellValue(worksheet, row, columnMapping["product"]);
                            }

                            // إضافة التفصيلة
                            details.Add(new SalesInvoiceDetail
                            {
                                Barcode = barcode,
                                ProductName = productName,
                                Quantity = quantity,
                                UnitPrice = unitPrice
                            });
                        }
                        catch (Exception ex)
                        {
                            // تسجيل الخطأ ومتابعة القراءة
                            System.Diagnostics.Debug.WriteLine($"خطأ في قراءة الصف {row}: {ex.Message}");
                            continue;
                        }
                    }
                }

                return details;
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في قراءة ملف Excel: {ex.Message}", ex);
            }
        }
        private int FindHeaderRow(ExcelWorksheet worksheet, int maxRows)
        {
            // الكلمات المفتاحية للبحث عن صف العناوين
            string[] headerKeywords = { "الباركود", "باركود", "barcode", "المنتج", "منتج", "product",
                                       "الكمية", "كمية", "quantity", "السعر", "سعر", "price" };

            for (int row = 1; row <= Math.Min(maxRows, 15); row++)
            {
                int matchCount = 0;

                for (int col = 1; col <= Math.Min(worksheet.Dimension?.Columns ?? 0, 10); col++)
                {
                    string cellValue = worksheet.Cells[row, col].Text?.Trim().ToLower() ?? "";

                    foreach (var keyword in headerKeywords)
                    {
                        if (cellValue.Contains(keyword.ToLower()))
                        {
                            matchCount++;
                            break;
                        }
                    }
                }

                // إذا وجدنا على الأقل 2 من الكلمات المفتاحية، هذا هو صف العناوين
                if (matchCount >= 2)
                {
                    return row;
                }
            }

            return -1; // لم يتم العثور على العناوين
        }

        /// <summary>
        /// تحديد مواقع الأعمدة بناءً على العناوين
        /// </summary>
        private Dictionary<string, int> GetColumnMapping(ExcelWorksheet worksheet, int headerRow)
        {
            var mapping = new Dictionary<string, int>();
            int columnCount = worksheet.Dimension?.Columns ?? 0;

            for (int col = 1; col <= columnCount; col++)
            {
                string header = worksheet.Cells[headerRow, col].Text?.Trim().ToLower() ?? "";

                if (string.IsNullOrWhiteSpace(header))
                    continue;

                // تحديد نوع العمود
                if (header.Contains("باركود") || header.Contains("barcode") || header.Contains("كود"))
                {
                    mapping["barcode"] = col;
                }
                else if (header.Contains("منتج") || header.Contains("product") || header.Contains("الصنف") || header.Contains("اسم"))
                {
                    mapping["product"] = col;
                }
                else if (header.Contains("كمية") || header.Contains("quantity") || header.Contains("عدد"))
                {
                    mapping["quantity"] = col;
                }
                else if (header.Contains("سعر") && !header.Contains("إجمالي") && !header.Contains("total"))
                {
                    mapping["price"] = col;
                }
                else if (header.Contains("إجمالي") || header.Contains("total"))
                {
                    mapping["total"] = col;
                }
            }

            return mapping;
        }

        /// <summary>
        /// قراءة قيمة الخلية بشكل آمن
        /// </summary>
        private string GetCellValue(ExcelWorksheet worksheet, int row, int col)
        {
            try
            {
                var cell = worksheet.Cells[row, col];

                // التعامل مع أنواع البيانات المختلفة
                if (cell.Value != null)
                {
                    return cell.Value.ToString().Trim();
                }

                return cell.Text?.Trim() ?? "";
            }
            catch
            {
                return "";
            }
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
                p.ImagePath,
                ISNULL(SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.RemainingQuantity ELSE 0 END), 0) 
                AS CurrentStock
            FROM 
                Products p
            LEFT JOIN 
                StockMovements sm ON p.ProductId = sm.ProductId
            GROUP BY 
                p.ProductId, p.ProductName, p.Barcode, p.ReferencePrice, p.MinimumStock, p.CreatedDate, p.ImagePath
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
                        ImagePath = row["ImagePath"] is DBNull ? null : row["ImagePath"].ToString()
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
            public decimal AverageCost { get; set; }
            public DateTime CreatedDate { get; set; }

            private string _imagePath;
            private BitmapImage _imageSource;

            public string ImagePath
            {
                get => _imagePath;
                set
                {
                    _imagePath = value;
                    LoadImageSource();
                }
            }

            public BitmapImage ImageSource
            {
                get => _imageSource;
                private set => _imageSource = value;
            }

            public bool HasImage => !string.IsNullOrEmpty(_imagePath);

            private void LoadImageSource()
            {
                if (string.IsNullOrEmpty(_imagePath))
                {
                    _imageSource = null;
                    return;
                }

                try
                {
                    string imagesFolder = Path.Combine(
                        AppDomain.CurrentDomain.BaseDirectory,
                        "ProductImages"
                    );
                    string fullPath = Path.Combine(imagesFolder, _imagePath);

                    if (File.Exists(fullPath))
                    {
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.UriSource = new Uri(fullPath, UriKind.Absolute);
                        bitmap.DecodePixelWidth = 60;
                        bitmap.EndInit();
                        bitmap.Freeze();
                        _imageSource = bitmap;
                    }
                    else
                    {
                        _imageSource = null;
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










