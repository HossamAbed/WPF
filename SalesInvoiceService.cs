//using System;
//using System.Collections.Generic;
//using System.Data;
//using System.Linq;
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

//        public int AddSalesInvoice(SalesInvoice invoice, List<SalesInvoiceDetail> details)
//        {
//            if (IsInvoiceNumberExists(invoice.InvoiceNumber))
//                throw new Exception("رقم الفاتورة موجود مسبقاً");

//            foreach (var detail in details)
//            {
//                int availableStock = GetCurrentStock(detail.ProductId);
//                if (detail.Quantity > availableStock)
//                    throw new Exception($"الكمية المطلوبة للمنتج ({detail.ProductName}) أكبر من المتاحة بالمخزون: {availableStock}");
//            }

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

//            foreach (var detail in details)
//            {
//                AddSalesInvoiceDetail(invoiceId, detail);
//                DeductStockForSales(detail.ProductId, detail.Quantity, invoiceId);
//            }

//            return invoiceId;
//        }

//        public void UpdateSalesInvoice(SalesInvoice invoice, List<SalesInvoiceDetail> details)
//        {
//            var oldDetails = GetSalesInvoiceDetails(invoice.InvoiceId);

//            foreach (var oldDetail in oldDetails)
//                ReverseStockForSales(oldDetail.ProductId, oldDetail.Quantity, invoice.InvoiceId);

//            DeleteSalesInvoiceDetails(invoice.InvoiceId);

//            foreach (var detail in details)
//            {
//                int availableStock = GetCurrentStock(detail.ProductId);
//                if (detail.Quantity > availableStock)
//                    throw new Exception($"الكمية المطلوبة للمنتج ({detail.ProductName}) أكبر من المتاحة بالمخزون: {availableStock}");
//            }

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

//            foreach (var detail in details)
//            {
//                AddSalesInvoiceDetail(invoice.InvoiceId, detail);
//                DeductStockForSales(detail.ProductId, detail.Quantity, invoice.InvoiceId);
//            }
//        }

//        public void DeleteSalesInvoice(int invoiceId)
//        {
//            var details = GetSalesInvoiceDetails(invoiceId);

//            foreach (var detail in details)
//                ReverseStockForSales(detail.ProductId, detail.Quantity, invoiceId);

//            DeleteSalesInvoiceDetails(invoiceId);

//            string deleteQuery = "DELETE FROM SalesInvoices WHERE InvoiceId = @InvoiceId";
//            var parameters = new Dictionary<string, object>
//            {
//                { "@InvoiceId", invoiceId }
//            };

//            _dbHelper.ExecuteNonQuery(deleteQuery, parameters);
//        }

//        #endregion

//        #region تفاصيل فواتير البيع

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

//        private void DeductStockForSales(int productId, int quantity, int invoiceId)
//        {
//            ConsumeStock(productId, quantity);

//            int remaining = GetCurrentStock(productId);

//            string query = @"
//                INSERT INTO StockMovements 
//                (ProductId, MovementType, Quantity, MovementDate, ReferenceId, ReferenceType, RemainingQuantity)
//                VALUES 
//                (@ProductId, 'OUT', @Quantity, GETDATE(), @ReferenceId, 'SALES', @RemainingQuantity)";

//            var parameters = new Dictionary<string, object>
//            {
//                { "@ProductId", productId },
//                { "@Quantity", quantity },
//                { "@ReferenceId", invoiceId },
//                { "@RemainingQuantity", remaining }
//            };

//            _dbHelper.ExecuteNonQuery(query, parameters);
//        }

//        private void ReverseStockForSales(int productId, int quantity, int invoiceId)
//        {
//            string deleteMovementQuery = @"
//                DELETE FROM StockMovements
//                WHERE ProductId = @ProductId AND ReferenceId = @ReferenceId AND ReferenceType = 'SALES' AND MovementType = 'OUT";

//            var deleteParams = new Dictionary<string, object>
//            {
//                { "@ProductId", productId },
//                { "@ReferenceId", invoiceId }
//            };

//            _dbHelper.ExecuteNonQuery(deleteMovementQuery, deleteParams);

//            string selectQuery = @"
//                SELECT MovementId, Quantity, RemainingQuantity
//                FROM StockMovements
//                WHERE ProductId = @ProductId AND MovementType = 'IN'
//                ORDER BY MovementDate ASC";

//            var selectParams = new Dictionary<string, object>
//            {
//                { "@ProductId", productId }
//            };

//            var inMovements = _dbHelper.ExecuteQuery(selectQuery, selectParams);
//            int remainingToReturn = quantity;

//            foreach (DataRow row in inMovements.Rows)
//            {
//                int movementId = Convert.ToInt32(row["MovementId"]);
//                int originalQty = Convert.ToInt32(row["Quantity"]);
//                int currentRemaining = Convert.ToInt32(row["RemainingQuantity"]);

//                int maxCanAdd = originalQty - currentRemaining;
//                int toReturn = Math.Min(maxCanAdd, remainingToReturn);

//                if (toReturn > 0)
//                {
//                    string updateQuery = @"
//                        UPDATE StockMovements
//                        SET RemainingQuantity = RemainingQuantity + @ToReturn
//                        WHERE MovementId = @MovementId";

//                    var updateParams = new Dictionary<string, object>
//                    {
//                        { "@ToReturn", toReturn },
//                        { "@MovementId", movementId }
//                    };

//                    _dbHelper.ExecuteNonQuery(updateQuery, updateParams);

//                    remainingToReturn -= toReturn;
//                    if (remainingToReturn <= 0)
//                        break;
//                }
//            }
//        }

//        private int GetCurrentStock(int productId)
//        {
//            string query = @"
//                SELECT ISNULL(SUM(CASE WHEN MovementType = 'IN' THEN Quantity ELSE -Quantity END), 0) AS Stock
//                FROM StockMovements
//                WHERE ProductId = @ProductId";

//            var parameters = new Dictionary<string, object>
//            {
//                { "@ProductId", productId }
//            };

//            return Convert.ToInt32(_dbHelper.ExecuteScalar(query, parameters));
//        }

//        private void ConsumeStock(int productId, int quantity)
//        {
//            string selectQuery = @"
//                SELECT MovementId, RemainingQuantity
//                FROM StockMovements
//                WHERE ProductId = @ProductId AND MovementType = 'IN' AND RemainingQuantity > 0
//                ORDER BY MovementDate ASC";

//            var parameters = new Dictionary<string, object>
//            {
//                { "@ProductId", productId }
//            };

//            var dt = _dbHelper.ExecuteQuery(selectQuery, parameters);
//            int remainingToConsume = quantity;

//            foreach (DataRow row in dt.Rows)
//            {
//                int movementId = Convert.ToInt32(row["MovementId"]);
//                int remainingInMovement = Convert.ToInt32(row["RemainingQuantity"]);

//                if (remainingInMovement <= 0) continue;

//                int quantityToDeduct = Math.Min(remainingToConsume, remainingInMovement);

//                string updateQuery = @"
//                    UPDATE StockMovements
//                    SET RemainingQuantity = RemainingQuantity - @QuantityToDeduct
//                    WHERE MovementId = @MovementId";

//                var updateParams = new Dictionary<string, object>
//                {
//                    { "@QuantityToDeduct", quantityToDeduct },
//                    { "@MovementId", movementId }
//                };

//                _dbHelper.ExecuteNonQuery(updateQuery, updateParams);

//                remainingToConsume -= quantityToDeduct;
//                if (remainingToConsume <= 0)
//                    break;
//            }

//            if (remainingToConsume > 0)
//                throw new Exception("لا توجد كمية كافية في المخزون لتنفيذ عملية البيع.");
//        }

//        #endregion

//        #region أدوات مساعدة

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
//                    TotalPrice = Convert.ToDecimal(row["Quantity"]) * Convert.ToDecimal(row["UnitPrice"])
//                });
//            }

//            return details;
//        }

//        public string GenerateInvoiceNumber()
//        {
//            string query = @"
//                SELECT ISNULL(MAX(CAST(SUBSTRING(InvoiceNumber, 4, LEN(InvoiceNumber)-3) AS INT)), 0) + 1
//                FROM SalesInvoices 
//                WHERE InvoiceNumber LIKE 'SAL%' AND ISNUMERIC(SUBSTRING(InvoiceNumber, 4, LEN(InvoiceNumber)-3)) = 1";

//            var nextNumber = Convert.ToInt32(_dbHelper.ExecuteScalar(query));
//            return $"SAL{nextNumber:D6}";
//        }

//        public List<Customer> GetAllCustomers()
//        {
//            var dt = _dbHelper.ExecuteQuery("SELECT * FROM Customers ORDER BY CustomerName");
//            var list = new List<Customer>();
//            foreach (DataRow row in dt.Rows)
//            {
//                list.Add(new Customer
//                {
//                    CustomerId = Convert.ToInt32(row["CustomerId"]),
//                    CustomerName = row["CustomerName"].ToString()
//                });
//            }
//            return list;
//        }

//        public List<Product> GetAllProducts()
//        {
//            var dt = _dbHelper.ExecuteQuery("SELECT * FROM Products ORDER BY ProductName");
//            var list = new List<Product>();
//            foreach (DataRow row in dt.Rows)
//            {
//                list.Add(new Product
//                {
//                    ProductId = Convert.ToInt32(row["ProductId"]),
//                    ProductName = row["ProductName"].ToString(),
//                    Barcode = row["Barcode"].ToString(),
//                    ReferencePrice = Convert.ToDecimal(row["ReferencePrice"]),
//                    MinimumStock = Convert.ToInt32(row["MinimumStock"]),
//                    CreatedDate = Convert.ToDateTime(row["CreatedDate"])
//                });
//            }
//            return list;
//        }

//        #endregion
//    }
//}
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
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
        /// إضافة فاتورة بيع جديدة
        /// </summary>
        public int AddSalesInvoice(SalesInvoice invoice, List<SalesInvoiceDetail> details)
        {
            // التحقق من عدم تكرار رقم الفاتورة
            if (IsInvoiceNumberExists(invoice.InvoiceNumber))
            {
                throw new Exception("رقم الفاتورة موجود مسبقاً");
            }

            // التحقق من توفر الكميات في المخزون
            ValidateStockAvailability(details);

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

            // إدراج تفاصيل الفاتورة
            foreach (var detail in details)
            {
                AddSalesInvoiceDetail(invoiceId, detail);

                // تحديث المخزون (تقليل الكمية)
                UpdateStockForSales(detail.ProductId, detail.Quantity, detail.UnitPrice, invoiceId);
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

            // عكس تأثير الفاتورة القديمة على المخزون (إرجاع الكميات)
            foreach (var oldDetail in oldDetails)
            {
                ReverseStockForSales(oldDetail.ProductId, oldDetail.Quantity, invoice.InvoiceId);
            }

            // التحقق من توفر الكميات الجديدة في المخزون
            ValidateStockAvailability(details);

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

            // إضافة التفاصيل الجديدة
            foreach (var detail in details)
            {
                AddSalesInvoiceDetail(invoice.InvoiceId, detail);

                // تحديث المخزون (تقليل الكمية)
                UpdateStockForSales(detail.ProductId, detail.Quantity, detail.UnitPrice, invoice.InvoiceId);
            }
        }

        /// <summary>
        /// حذف فاتورة بيع
        /// </summary>
        public void DeleteSalesInvoice(int invoiceId)
        {
            // الحصول على تفاصيل الفاتورة لعكس تأثيرها على المخزون
            var details = GetSalesInvoiceDetails(invoiceId);

            // عكس تأثير الفاتورة على المخزون (إرجاع الكميات)
            foreach (var detail in details)
            {
                ReverseStockForSales(detail.ProductId, detail.Quantity, invoiceId);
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
        /// التحقق من توفر الكميات في المخزون قبل البيع
        /// </summary>
        private void ValidateStockAvailability(List<SalesInvoiceDetail> details)
        {
            foreach (var detail in details)
            {
                int availableStock = GetProductAvailableStock(detail.ProductId);
                if (availableStock < detail.Quantity)
                {
                    string productName = GetProductName(detail.ProductId);
                    throw new Exception($"الكمية المطلوبة للمنتج '{productName}' غير متوفرة في المخزون.\nالمتوفر: {availableStock}، المطلوب: {detail.Quantity}");
                }
            }
        }

        /// <summary>
        /// الحصول على الكمية المتاحة للمنتج في المخزون
        /// </summary>
        public int GetProductAvailableStock(int productId)
        {
            string query = @"
                SELECT ISNULL(SUM(
                    CASE 
                        WHEN MovementType = 'IN' THEN RemainingQuantity
                        WHEN MovementType = 'OUT' THEN -Quantity
                        ELSE 0
                    END
                ), 0) as AvailableStock
                FROM StockMovements 
                WHERE ProductId = @ProductId";

            var parameters = new Dictionary<string, object>
            {
                { "@ProductId", productId }
            };

            var result = _dbHelper.ExecuteScalar(query, parameters);
            return Convert.ToInt32(result ?? 0);
        }

        /// <summary>
        /// تحديث المخزون عند البيع (تقليل الكمية)
        /// </summary>
        private void UpdateStockForSales(int productId, int quantity, decimal unitPrice, int invoiceId)
        {
            // إضافة حركة خروج للمخزون
            string insertMovementQuery = @"
                INSERT INTO StockMovements (ProductId, MovementType, Quantity, UnitCost, RemainingQuantity, ReferenceId, ReferenceType)
                VALUES (@ProductId, 'OUT', @Quantity, @UnitCost, 0, @ReferenceId, 'SALES')";

            var parameters = new Dictionary<string, object>
            {
                { "@ProductId", productId },
                { "@Quantity", quantity },
                { "@UnitCost", unitPrice },
                { "@ReferenceId", invoiceId }
            };

            _dbHelper.ExecuteNonQuery(insertMovementQuery, parameters);

            // تحديث الكميات المتبقية في حركات الدخول (FIFO - أول داخل أول خارج)
            UpdateRemainingQuantitiesForSales(productId, quantity);
        }

        /// <summary>
        /// تحديث الكميات المتبقية في حركات الدخول باستخدام FIFO
        /// </summary>
        private void UpdateRemainingQuantitiesForSales(int productId, int soldQuantity)
        {
            // الحصول على حركات الدخول مرتبة بالتاريخ (FIFO)
            string getInMovementsQuery = @"
                SELECT MovementId, RemainingQuantity
                FROM StockMovements
                WHERE ProductId = @ProductId 
                  AND MovementType = 'IN' 
                  AND RemainingQuantity > 0
                ORDER BY MovementDate, MovementId";

            var parameters = new Dictionary<string, object>
            {
                { "@ProductId", productId }
            };

            var dt = _dbHelper.ExecuteQuery(getInMovementsQuery, parameters);

            int remainingToDeduct = soldQuantity;

            foreach (DataRow row in dt.Rows)
            {
                if (remainingToDeduct <= 0) break;

                int movementId = Convert.ToInt32(row["MovementId"]);
                int currentRemaining = Convert.ToInt32(row["RemainingQuantity"]);

                int deductAmount = Math.Min(remainingToDeduct, currentRemaining);
                int newRemaining = currentRemaining - deductAmount;

                // تحديث الكمية المتبقية
                string updateQuery = @"
                    UPDATE StockMovements 
                    SET RemainingQuantity = @NewRemaining
                    WHERE MovementId = @MovementId";

                var updateParams = new Dictionary<string, object>
                {
                    { "@NewRemaining", newRemaining },
                    { "@MovementId", movementId }
                };

                _dbHelper.ExecuteNonQuery(updateQuery, updateParams);

                remainingToDeduct -= deductAmount;
            }
        }

        /// <summary>
        /// عكس تأثير المخزون عند تعديل أو حذف فاتورة بيع (إرجاع الكميات)
        /// </summary>
        private void ReverseStockForSales(int productId, int quantity, int invoiceId)
        {
            // حذف حركة الخروج المرتبطة بهذه الفاتورة
            string deleteMovementQuery = @"
                DELETE FROM StockMovements 
                WHERE ProductId = @ProductId 
                  AND ReferenceId = @ReferenceId 
                  AND ReferenceType = 'SALES' 
                  AND MovementType = 'OUT'";

            var deleteParams = new Dictionary<string, object>
            {
                { "@ProductId", productId },
                { "@ReferenceId", invoiceId }
            };

            _dbHelper.ExecuteNonQuery(deleteMovementQuery, deleteParams);

            // إعادة الكميات إلى حركات الدخول (العكس من FIFO)
            RestoreQuantitiesToInMovements(productId, quantity);
        }

        /// <summary>
        /// إعادة الكميات إلى حركات الدخول
        /// </summary>
        private void RestoreQuantitiesToInMovements(int productId, int quantityToRestore)
        {
            // الحصول على حركات الدخول مرتبة بالتاريخ العكسي (آخر داخل أول راجع)
            string getInMovementsQuery = @"
                SELECT MovementId, Quantity, RemainingQuantity
                FROM StockMovements
                WHERE ProductId = @ProductId 
                  AND MovementType = 'IN'
                ORDER BY MovementDate DESC, MovementId DESC";

            var parameters = new Dictionary<string, object>
            {
                { "@ProductId", productId }
            };

            var dt = _dbHelper.ExecuteQuery(getInMovementsQuery, parameters);

            int remainingToRestore = quantityToRestore;

            foreach (DataRow row in dt.Rows)
            {
                if (remainingToRestore <= 0) break;

                int movementId = Convert.ToInt32(row["MovementId"]);
                int totalQuantity = Convert.ToInt32(row["Quantity"]);
                int currentRemaining = Convert.ToInt32(row["RemainingQuantity"]);

                int maxCanRestore = totalQuantity - currentRemaining;
                int restoreAmount = Math.Min(remainingToRestore, maxCanRestore);

                if (restoreAmount > 0)
                {
                    int newRemaining = currentRemaining + restoreAmount;

                    // تحديث الكمية المتبقية
                    string updateQuery = @"
                        UPDATE StockMovements 
                        SET RemainingQuantity = @NewRemaining
                        WHERE MovementId = @MovementId";

                    var updateParams = new Dictionary<string, object>
                    {
                        { "@NewRemaining", newRemaining },
                        { "@MovementId", movementId }
                    };

                    _dbHelper.ExecuteNonQuery(updateQuery, updateParams);

                    remainingToRestore -= restoreAmount;
                }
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
            return result?.ToString() ?? "منتج غير معروف";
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
                SELECT ISNULL(MAX(CAST(SUBSTRING(InvoiceNumber, 4, LEN(InvoiceNumber)-3) AS INT)), 0) + 1
                FROM SalesInvoices 
                WHERE InvoiceNumber LIKE 'SAL%' AND ISNUMERIC(SUBSTRING(InvoiceNumber, 4, LEN(InvoiceNumber)-3)) = 1";

            var nextNumber = Convert.ToInt32(_dbHelper.ExecuteScalar(query));
            return $"SAL{nextNumber:D6}"; // مثل SAL000001
        }

        /// <summary>
        /// الحصول على تفاصيل المخزون للمنتج (للعرض في الواجهة)
        /// </summary>
        public ProductStockInfo GetProductStockInfo(int productId)
        {
            string query = @"
                SELECT 
                    p.ProductName,
                    p.Barcode,
                    p.ReferencePrice,
                    p.MinimumStock,
                    ISNULL(SUM(
                        CASE 
                            WHEN sm.MovementType = 'IN' THEN sm.RemainingQuantity
                            WHEN sm.MovementType = 'OUT' THEN -sm.Quantity
                            ELSE 0
                        END
                    ), 0) as CurrentStock
                FROM Products p
                LEFT JOIN StockMovements sm ON p.ProductId = sm.ProductId
                WHERE p.ProductId = @ProductId
                GROUP BY p.ProductId, p.ProductName, p.Barcode, p.ReferencePrice, p.MinimumStock";

            var parameters = new Dictionary<string, object>
            {
                { "@ProductId", productId }
            };

            var dt = _dbHelper.ExecuteQuery(query, parameters);

            if (dt.Rows.Count > 0)
            {
                var row = dt.Rows[0];
                return new ProductStockInfo
                {
                    ProductId = productId,
                    ProductName = row["ProductName"].ToString(),
                    Barcode = row["Barcode"].ToString(),
                    ReferencePrice = Convert.ToDecimal(row["ReferencePrice"]),
                    MinimumStock = Convert.ToInt32(row["MinimumStock"]),
                    CurrentStock = Convert.ToInt32(row["CurrentStock"])
                };
            }

            return null;
        }

        #endregion
    }

    /// <summary>
    /// معلومات مخزون المنتج للعرض
    /// </summary>
    public class ProductStockInfo
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; }
        public string Barcode { get; set; }
        public decimal ReferencePrice { get; set; }
        public int MinimumStock { get; set; }
        public int CurrentStock { get; set; }
        public bool IsLowStock => CurrentStock <= MinimumStock;
    }
}