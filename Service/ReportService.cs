using System;
using System.Collections.Generic;
using System.Data;
using WarehouseSystem.Data;
using WarehouseSystem.Models;

namespace WarehouseSystem.Services
{
    public class ReportService
    {
        private readonly DatabaseHelper dbHelper;

        public ReportService()
        {
            dbHelper = new DatabaseHelper();
        }

        #region تقرير حركة المخزون
        public DataTable GetStockMovementReport(DateTime fromDate, DateTime toDate, int productId = 0)
        {
            string query = @"
                SELECT 
                    p.ProductName,
                    sm.MovementType,
                    sm.Quantity,
                    sm.UnitCost,
                    sm.RemainingQuantity,
                    sm.MovementDate,
                    CASE 
                        WHEN sm.ReferenceType = 'Purchase' THEN 'فاتورة شراء رقم: ' + CAST(sm.ReferenceId as NVARCHAR)
                        WHEN sm.ReferenceType = 'Sale' THEN 'فاتورة بيع رقم: ' + CAST(sm.ReferenceId as NVARCHAR)
                        ELSE 'تعديل مخزون'
                    END as ReferenceInfo
                FROM StockMovements sm
                INNER JOIN Products p ON sm.ProductId = p.ProductId
                WHERE sm.MovementDate >= @FromDate 
                    AND sm.MovementDate <= @ToDate
                    AND (@ProductId = 0 OR sm.ProductId = @ProductId)
                ORDER BY sm.MovementDate DESC, p.ProductName";

            var parameters = new Dictionary<string, object>
            {
                { "@FromDate", fromDate },
                { "@ToDate", toDate.AddDays(1).AddSeconds(-1) },
                { "@ProductId", productId }
            };

            return dbHelper.ExecuteQuery(query, parameters);
        }
        #endregion

        #region تقرير المبيعات اليومية
        public DataTable GetDailySalesReport(DateTime fromDate, DateTime toDate)
        {
            string query = @"
                SELECT 
                    CAST(si.InvoiceDate as DATE) as SaleDate,
                    COUNT(*) as InvoicesCount,
                    SUM(si.TotalAmount) as TotalAmount
                FROM SalesInvoices si
                WHERE si.InvoiceDate >= @FromDate 
                    AND si.InvoiceDate <= @ToDate
                GROUP BY CAST(si.InvoiceDate as DATE)
                ORDER BY SaleDate DESC";

            var parameters = new Dictionary<string, object>
            {
                { "@FromDate", fromDate },
                { "@ToDate", toDate.AddDays(1).AddSeconds(-1) }
            };

            return dbHelper.ExecuteQuery(query, parameters);
        }
        #endregion

        #region تقرير أفضل المنتجات
        public DataTable GetTopProductsReport(DateTime fromDate, DateTime toDate)
        {
            string query = @"
                SELECT 
                    ROW_NUMBER() OVER (ORDER BY SUM(sid.Quantity) DESC) as Rank,
                    p.ProductName,
                    SUM(sid.Quantity) as TotalQuantity,
                    SUM(sid.TotalPrice) as TotalAmount
                FROM SalesInvoiceDetails sid
                INNER JOIN Products p ON sid.ProductId = p.ProductId
                INNER JOIN SalesInvoices si ON sid.InvoiceId = si.InvoiceId
                WHERE si.InvoiceDate >= @FromDate 
                    AND si.InvoiceDate <= @ToDate
                GROUP BY p.ProductId, p.ProductName
                ORDER BY TotalQuantity DESC";

            var parameters = new Dictionary<string, object>
            {
                { "@FromDate", fromDate },
                { "@ToDate", toDate.AddDays(1).AddSeconds(-1) }
            };

            return dbHelper.ExecuteQuery(query, parameters);
        }
        #endregion

        #region تقرير العملاء
        public DataTable GetCustomersReport(DateTime fromDate, DateTime toDate)
        {
            string query = @"
                SELECT 
                    c.CustomerName,
                    c.Phone,
                    COUNT(si.InvoiceId) as InvoicesCount,
                    SUM(si.TotalAmount) as TotalAmount,
                    MAX(si.InvoiceDate) as LastPurchaseDate
                FROM Customers c
                LEFT JOIN SalesInvoices si ON c.CustomerId = si.CustomerId
                    AND si.InvoiceDate >= @FromDate 
                    AND si.InvoiceDate <= @ToDate
                WHERE si.InvoiceId IS NOT NULL
                GROUP BY c.CustomerId, c.CustomerName, c.Phone
                ORDER BY TotalAmount DESC";

            var parameters = new Dictionary<string, object>
            {
                { "@FromDate", fromDate },
                { "@ToDate", toDate.AddDays(1).AddSeconds(-1) }
            };

            return dbHelper.ExecuteQuery(query, parameters);
        }
        #endregion

        #region تقرير الموردين
        public DataTable GetSuppliersReport(DateTime fromDate, DateTime toDate)
        {
            string query = @"
                SELECT 
                    s.SupplierName,
                    s.Phone,
                    COUNT(pi.InvoiceId) as InvoicesCount,
                    SUM(pi.TotalAmount) as TotalAmount,
                    MAX(pi.InvoiceDate) as LastInvoiceDate
                FROM Suppliers s
                LEFT JOIN PurchaseInvoices pi ON s.SupplierId = pi.SupplierId
                    AND pi.InvoiceDate >= @FromDate 
                    AND pi.InvoiceDate <= @ToDate
                WHERE pi.InvoiceId IS NOT NULL
                GROUP BY s.SupplierId, s.SupplierName, s.Phone
                ORDER BY TotalAmount DESC";

            var parameters = new Dictionary<string, object>
            {
                { "@FromDate", fromDate },
                { "@ToDate", toDate.AddDays(1).AddSeconds(-1) }
            };

            return dbHelper.ExecuteQuery(query, parameters);
        }
        #endregion

        #region تقرير الأرباح
        public DataTable GetProfitReport(DateTime fromDate, DateTime toDate)
        {
            string query = @"
                WITH SalesData AS (
                    SELECT 
                        p.ProductId,
                        p.ProductName,
                        SUM(sid.Quantity) as SoldQuantity,
                        SUM(sid.TotalPrice) as SalesAmount,
                        AVG(sid.UnitPrice) as AvgSalePrice
                    FROM SalesInvoiceDetails sid
                    INNER JOIN Products p ON sid.ProductId = p.ProductId
                    INNER JOIN SalesInvoices si ON sid.InvoiceId = si.InvoiceId
                    WHERE si.InvoiceDate >= @FromDate 
                        AND si.InvoiceDate <= @ToDate
                    GROUP BY p.ProductId, p.ProductName
                ),
                CostData AS (
                    SELECT 
                        ProductId,
                        AVG(UnitCost) as AvgCost
                    FROM StockMovements 
                    WHERE MovementType = 'In' 
                        AND UnitCost > 0
                        AND MovementDate <= @ToDate
                    GROUP BY ProductId
                )
                SELECT 
                    sd.ProductName,
                    sd.SoldQuantity,
                    sd.SalesAmount,
                    (sd.SoldQuantity * ISNULL(cd.AvgCost, 0)) as CostAmount,
                    (sd.SalesAmount - (sd.SoldQuantity * ISNULL(cd.AvgCost, 0))) as Profit,
                    CASE 
                        WHEN sd.SalesAmount > 0 
                        THEN ((sd.SalesAmount - (sd.SoldQuantity * ISNULL(cd.AvgCost, 0))) / sd.SalesAmount * 100)
                        ELSE 0
                    END as ProfitPercentage
                FROM SalesData sd
                LEFT JOIN CostData cd ON sd.ProductId = cd.ProductId
                ORDER BY Profit DESC";

            var parameters = new Dictionary<string, object>
            {
                { "@FromDate", fromDate },
                { "@ToDate", toDate.AddDays(1).AddSeconds(-1) }
            };

            return dbHelper.ExecuteQuery(query, parameters);
        }
        #endregion

        #region وظائف مساعدة
        public List<Product> GetProducts()
        {
            string query = "SELECT ProductId, ProductName, Barcode, ReferencePrice FROM Products ORDER BY ProductName";

            var dataTable = dbHelper.ExecuteQuery(query);
            var products = new List<Product>();

            foreach (DataRow row in dataTable.Rows)
            {
                products.Add(new Product
                {
                    ProductId = Convert.ToInt32(row["ProductId"]),
                    ProductName = row["ProductName"].ToString(),
                    Barcode = row["Barcode"].ToString(),
                    ReferencePrice = Convert.ToDecimal(row["ReferencePrice"])
                });
            }

            return products;
        }

        public DataTable GetCurrentStockStatus()
        {
            string query = @"
                SELECT 
                    p.ProductName,
                    p.Barcode,
                    ISNULL(SUM(CASE WHEN sm.MovementType = 'In' THEN sm.Quantity ELSE -sm.Quantity END), 0) as CurrentStock,
                    p.MinimumStock,
                    p.ReferencePrice,
                    CASE 
                        WHEN ISNULL(SUM(CASE WHEN sm.MovementType = 'In' THEN sm.Quantity ELSE -sm.Quantity END), 0) <= p.MinimumStock 
                        THEN 'منخفض' 
                        ELSE 'طبيعي' 
                    END as StockStatus
                FROM Products p
                LEFT JOIN StockMovements sm ON p.ProductId = sm.ProductId
                GROUP BY p.ProductId, p.ProductName, p.Barcode, p.MinimumStock, p.ReferencePrice
                ORDER BY p.ProductName";

            return dbHelper.ExecuteQuery(query);
        }

        public DataTable GetStockValuation()
        {
            string query = @"
                SELECT 
                    p.ProductName,
                    ISNULL(SUM(CASE WHEN sm.MovementType = 'In' THEN sm.Quantity ELSE -sm.Quantity END), 0) as CurrentStock,
                    ISNULL(AVG(CASE WHEN sm.MovementType = 'In' THEN sm.UnitCost END), p.ReferencePrice) as AvgCost,
                    (ISNULL(SUM(CASE WHEN sm.MovementType = 'In' THEN sm.Quantity ELSE -sm.Quantity END), 0) * 
                     ISNULL(AVG(CASE WHEN sm.MovementType = 'In' THEN sm.UnitCost END), p.ReferencePrice)) as StockValue
                FROM Products p
                LEFT JOIN StockMovements sm ON p.ProductId = sm.ProductId
                GROUP BY p.ProductId, p.ProductName, p.ReferencePrice
                HAVING ISNULL(SUM(CASE WHEN sm.MovementType = 'In' THEN sm.Quantity ELSE -sm.Quantity END), 0) > 0
                ORDER BY StockValue DESC";

            return dbHelper.ExecuteQuery(query);
        }
        #endregion
    }
}