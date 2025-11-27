using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Windows;
using WarehouseSystem.Data;
using WarehouseSystem.Models;

namespace WarehouseSystem.Windows
{
    public partial class ProductDetailsWindow : Window
    {
        private DatabaseHelper dbHelper;
        private int productId;

        public ProductDetailsWindow(int productId)
        {
            InitializeComponent();
            dbHelper = new DatabaseHelper();
            this.productId = productId;
            LoadProductDetails();
        }

        private void LoadProductDetails()
        {
            try
            {
                LoadBasicInfo();
                LoadStockMovements();
                LoadStatistics();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"خطأ في تحميل تفاصيل المنتج:\n{ex.Message}", "خطأ",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                this.Close();
            }
        }

        private void LoadBasicInfo()
        {
            string query = @"
                SELECT 
                        p.ProductId,
                        p.ProductName,
                        p.Barcode,
                        p.ReferencePrice,
                        p.CreatedDate,
                        ISNULL(SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity ELSE 0 END), 0) -
                        ISNULL(SUM(CASE WHEN sm.MovementType = 'OUT' THEN sm.Quantity ELSE 0 END), 0) 
                        AS CurrentStock,
                        CASE 
                            WHEN SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity END) > 0 
                            THEN SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity * sm.UnitCost END) 
                                 / SUM(CASE WHEN sm.MovementType = 'IN' THEN sm.Quantity END)
                            ELSE 0 
                        END AS AverageCost
                    FROM 
                        Products p
                    LEFT JOIN 
                        StockMovements sm ON p.ProductId = sm.ProductId
                    WHERE 
                        p.ProductId = @ProductId
                    GROUP BY 
                        p.ProductId, p.ProductName, p.Barcode, p.ReferencePrice, p.CreatedDate
                    ORDER BY 
                        p.ProductName;
                    ";
                    
                    var parameters = new Dictionary<string, object>
                         {
                             { "@ProductId", productId }
                         };
                        
            DataTable dt = dbHelper.ExecuteQuery(query, parameters);

            if (dt.Rows.Count > 0)
            {
                DataRow row = dt.Rows[0];

                lblProductId.Text = row["ProductId"].ToString();
                lblBarcode.Text = row["Barcode"].ToString();
                lblProductName.Text = row["ProductName"].ToString();
                lblReferencePrice.Text = Convert.ToDecimal(row["ReferencePrice"]).ToString("F2") + " ج.م";
                lblCreatedDate.Text = Convert.ToDateTime(row["CreatedDate"]).ToString("yyyy/MM/dd HH:mm");

                int currentStock = Convert.ToInt32(row["CurrentStock"]);
                decimal averageCost = Convert.ToDecimal(row["AverageCost"]);

                lblCurrentStock.Text = currentStock.ToString() + " علبة";
                lblAverageCost.Text = averageCost.ToString("F2") + " ج.م";
                lblStockValue.Text = (currentStock * averageCost).ToString("F2") + " ج.م";

                // تحديث العنوان
                lblTitle.Text = $"تفاصيل المنتج: {row["ProductName"]}";
                this.Title = $"تفاصيل المنتج: {row["ProductName"]}";
            }
        }

        private void LoadStockMovements()
        {
            string query = @"
        SELECT TOP 20
            sm.MovementDate,
            sm.MovementType,
            sm.Quantity,
            sm.UnitCost,
            sm.RemainingQuantity,
            
            -- ✅ إضافة حقول مفقودة
            CASE 
                WHEN sm.ReferenceType = 'Purchase' THEN 'ش-' + CAST(sm.ReferenceId AS NVARCHAR)
                WHEN sm.ReferenceType = 'Sale' THEN 'ب-' + CAST(sm.ReferenceId AS NVARCHAR)
                ELSE 'تعديل'
            END AS InvoiceNumber,
            
            CASE 
                WHEN sm.ReferenceType = 'Purchase' THEN N'فاتورة شراء'
                WHEN sm.ReferenceType = 'Sale' THEN N'فاتورة بيع'
                ELSE N'تسوية مخزون'
            END AS Reference
            
        FROM StockMovements sm
        WHERE sm.ProductId = @ProductId
        ORDER BY sm.MovementDate DESC";

            var parameters = new Dictionary<string, object>
    {
        { "@ProductId", productId }
    };

            DataTable dt = dbHelper.ExecuteQuery(query, parameters);

            var movements = new List<StockMovementView>();

            foreach (DataRow row in dt.Rows)
            {
                movements.Add(new StockMovementView
                {
                    MovementDate = Convert.ToDateTime(row["MovementDate"]),
                    MovementType = GetMovementTypeText(row["MovementType"].ToString()),
                    Quantity = Convert.ToInt32(row["Quantity"]),
                    UnitCost = row["UnitCost"] != DBNull.Value ? Convert.ToDecimal(row["UnitCost"]) : 0,
                    RemainingQuantity = Convert.ToInt32(row["RemainingQuantity"]),
                    InvoiceNumber = row["InvoiceNumber"].ToString(),
                    Reference = row["Reference"].ToString()
                });
            }

            dgStockMovements.ItemsSource = movements;
        }
        private void LoadStatistics()
        {
            try
            {
                // إجمالي المشتريات
                string purchaseQuery = @"
                    SELECT ISNULL(SUM(sm.Quantity), 0) as TotalPurchases
                    FROM StockMovements sm
                    WHERE sm.ProductId = @ProductId AND sm.MovementType = 'IN'";

                var parameters = new Dictionary<string, object>
                {
                    { "@ProductId", productId }
                };

                object purchaseResult = dbHelper.ExecuteScalar(purchaseQuery, parameters);
                int totalPurchases = Convert.ToInt32(purchaseResult);
                lblTotalPurchases.Text = totalPurchases.ToString() + " علبة";

                // إجمالي المبيعات
                string salesQuery = @"
                    SELECT ISNULL(ABS(SUM(sm.Quantity)), 0) as TotalSales
                    FROM StockMovements sm
                    WHERE sm.ProductId = @ProductId AND sm.MovementType = 'OUT'";

                object salesResult = dbHelper.ExecuteScalar(salesQuery, parameters);
                int totalSales = Convert.ToInt32(salesResult);
                lblTotalSales.Text = totalSales.ToString() + " علبة";

                // حساب معدل الدوران
                if (totalPurchases > 0)
                {
                    double turnoverRate = (double)totalSales / totalPurchases * 100;
                    lblTurnoverRate.Text = turnoverRate.ToString("F1") + "%";
                }
                else
                {
                    lblTurnoverRate.Text = "0%";
                }
            }
            catch (Exception ex)
            {
                lblTotalPurchases.Text = "خطأ";
                lblTotalSales.Text = "خطأ";
                lblTurnoverRate.Text = "خطأ";
            }
        }

        private string GetMovementTypeText(string movementType)
        {
            switch (movementType.ToUpper())
            {
                case "IN":
                    return "دخول";
                case "OUT":
                    return "خروج";
                case "ADJUSTMENT":
                    return "تسوية";
                default:
                    return movementType;
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }

    // فئة مساعدة لعرض حركات المخزون
    public class StockMovementView
    {
        public DateTime MovementDate { get; set; }
        public string MovementType { get; set; }
        public int Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public int RemainingQuantity { get; set; }
        public string InvoiceNumber { get; set; }
        public string Reference { get; set; }
    }
}