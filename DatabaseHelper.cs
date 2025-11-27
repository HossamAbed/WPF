using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.IO;
using WarehouseSystem.Models;

namespace WarehouseSystem.Data
{
    public class DatabaseHelper
    {
        private readonly string _connectionString;

        public DatabaseHelper()
        {
            _connectionString = ConfigurationManager.ConnectionStrings["WarehouseDB"]?.ConnectionString
                 ?? @"Data Source=(LocalDB)\MSSQLLocalDB;AttachDbFilename=|DataDirectory|\WarehouseDB.mdf;Integrated Security=True;Connect Timeout=30";
        }

        #region Database Operations (الموجودة عندك)

        private SqlParameter[] ConvertToSqlParameters(Dictionary<string, object> parameters)
        {
            var sqlParams = new List<SqlParameter>();
            foreach (var param in parameters)
            {
                sqlParams.Add(new SqlParameter(param.Key, param.Value ?? DBNull.Value));
            }
            return sqlParams.ToArray();
        }

        public DataTable ExecuteQuery(string query, Dictionary<string, object> parameters = null)
        {
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                using (var command = new SqlCommand(query, connection))
                {
                    if (parameters != null)
                        command.Parameters.AddRange(ConvertToSqlParameters(parameters));

                    using (var adapter = new SqlDataAdapter(command))
                    {
                        var dataTable = new DataTable();
                        adapter.Fill(dataTable);
                        return dataTable;
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في تنفيذ الاستعلام: {ex.Message}");
            }
        }

        public object ExecuteScalar(string query, Dictionary<string, object> parameters = null)
        {
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                using (var command = new SqlCommand(query, connection))
                {
                    connection.Open();
                    if (parameters != null)
                        command.Parameters.AddRange(ConvertToSqlParameters(parameters));

                    return command.ExecuteScalar();
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في تنفيذ الاستعلام: {ex.Message}");
            }
        }

        public int ExecuteNonQuery(string query, Dictionary<string, object> parameters = null)
        {
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                using (var command = new SqlCommand(query, connection))
                {
                    connection.Open();
                    if (parameters != null)
                        command.Parameters.AddRange(ConvertToSqlParameters(parameters));

                    return command.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في تنفيذ العملية: {ex.Message}");
            }
        }

        public Product GetProductByBarcode(string barcode)
        {
            string query = @"SELECT TOP 1 * FROM Products WHERE Barcode = @Barcode";

            var parameters = new Dictionary<string, object>
            {
                { "@Barcode", barcode }
            };

            var result = ExecuteQuery(query, parameters);
            if (result.Rows.Count == 0)
                return null;

            var row = result.Rows[0];

            return new Product
            {
                ProductId = Convert.ToInt32(row["ProductId"]),
                ProductName = row["ProductName"].ToString(),
                Barcode = row["Barcode"].ToString(),
                ReferencePrice = Convert.ToDecimal(row["ReferencePrice"]),
                ImagePath = row["ImagePath"]?.ToString() // ✅ المسار بدل Binary
            };
        }

        #endregion

        #region Product Images Management (جديد)

        /// <summary>
        /// الحصول على مجلد الصور - يتم إنشاؤه تلقائياً إذا لم يكن موجوداً
        /// </summary>
        public static string GetProductImagesFolder()
        {
            string imagesFolder = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "ProductImages"
            );

            if (!Directory.Exists(imagesFolder))
            {
                Directory.CreateDirectory(imagesFolder);
            }

            return imagesFolder;
        }

        /// <summary>
        /// حفظ صورة منتج وإرجاع اسم الملف
        /// </summary>
        /// <param name="imageBytes">بيانات الصورة</param>
        /// <param name="productBarcode">باركود المنتج (للتسمية)</param>
        /// <returns>اسم الملف المحفوظ</returns>
        public static string SaveProductImage(byte[] imageBytes, string productBarcode)
        {
            if (imageBytes == null || imageBytes.Length == 0)
                throw new ArgumentException("بيانات الصورة فارغة");

            if (string.IsNullOrWhiteSpace(productBarcode))
                throw new ArgumentException("الباركود مطلوب");

            try
            {
                string imagesFolder = GetProductImagesFolder();

                // تنظيف الباركود من الرموز غير المسموحة في أسماء الملفات
                string safeBarcode = string.Join("_", productBarcode.Split(Path.GetInvalidFileNameChars()));

                // إنشاء اسم ملف فريد
                string fileName = $"{safeBarcode}_{DateTime.Now:yyyyMMddHHmmss}.jpg";
                string fullPath = Path.Combine(imagesFolder, fileName);

                // حفظ الملف
                File.WriteAllBytes(fullPath, imageBytes);

                return fileName; // نرجع اسم الملف فقط مش المسار الكامل
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في حفظ الصورة: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// حفظ صورة منتج من مسار ملف موجود
        /// </summary>
        public static string SaveProductImageFromPath(string sourceImagePath, string productBarcode)
        {
            if (string.IsNullOrWhiteSpace(sourceImagePath))
                throw new ArgumentException("مسار الصورة فارغ");

            if (!File.Exists(sourceImagePath))
                throw new FileNotFoundException("الصورة غير موجودة", sourceImagePath);

            byte[] imageBytes = File.ReadAllBytes(sourceImagePath);
            return SaveProductImage(imageBytes, productBarcode);
        }

        /// <summary>
        /// حذف صورة منتج
        /// </summary>
        /// <param name="imagePath">اسم الملف أو المسار النسبي</param>
        public static void DeleteProductImage(string imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath))
                return;

            try
            {
                string imagesFolder = GetProductImagesFolder();

                // يمكن أن يكون المسار كامل أو مجرد اسم ملف
                string fullPath = Path.IsPathRooted(imagePath)
                    ? imagePath
                    : Path.Combine(imagesFolder, imagePath);

                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                }
            }
            catch (Exception ex)
            {
                // نسجل الخطأ لكن ما نوقفش البرنامج
                System.Diagnostics.Debug.WriteLine($"خطأ في حذف الصورة: {ex.Message}");
            }
        }

        /// <summary>
        /// تحميل صورة منتج كـ byte array
        /// </summary>
        /// <param name="imagePath">اسم الملف أو المسار النسبي</param>
        /// <returns>بيانات الصورة أو null إذا لم توجد</returns>
        public static byte[] LoadProductImage(string imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath))
                return null;

            try
            {
                string imagesFolder = GetProductImagesFolder();

                string fullPath = Path.IsPathRooted(imagePath)
                    ? imagePath
                    : Path.Combine(imagesFolder, imagePath);

                if (File.Exists(fullPath))
                {
                    return File.ReadAllBytes(fullPath);
                }

                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"خطأ في تحميل الصورة: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// الحصول على المسار الكامل لصورة منتج
        /// </summary>
        public static string GetProductImageFullPath(string imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath))
                return null;

            string imagesFolder = GetProductImagesFolder();

            string fullPath = Path.IsPathRooted(imagePath)
                ? imagePath
                : Path.Combine(imagesFolder, imagePath);

            return File.Exists(fullPath) ? fullPath : null;
        }

        /// <summary>
        /// التحقق من وجود صورة منتج
        /// </summary>
        public static bool ProductImageExists(string imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath))
                return false;

            string fullPath = GetProductImageFullPath(imagePath);
            return fullPath != null;
        }

        /// <summary>
        /// الحصول على حجم صورة منتج بالبايت
        /// </summary>
        public static long GetProductImageSize(string imagePath)
        {
            string fullPath = GetProductImageFullPath(imagePath);

            if (fullPath == null)
                return 0;

            var fileInfo = new FileInfo(fullPath);
            return fileInfo.Length;
        }

        /// <summary>
        /// تنظيف الصور غير المستخدمة (الصور الموجودة في المجلد لكن مش في قاعدة البيانات)
        /// </summary>
        public int CleanupUnusedProductImages()
        {
            try
            {
                string imagesFolder = GetProductImagesFolder();

                // الحصول على كل الصور من قاعدة البيانات
                string query = "SELECT ImagePath FROM Products WHERE ImagePath IS NOT NULL";
                var dbImages = ExecuteQuery(query);

                var usedImages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (DataRow row in dbImages.Rows)
                {
                    string imagePath = row["ImagePath"]?.ToString();
                    if (!string.IsNullOrEmpty(imagePath))
                    {
                        usedImages.Add(imagePath);
                    }
                }

                // الحصول على كل الملفات في المجلد
                var allFiles = Directory.GetFiles(imagesFolder, "*.jpg")
                    .Concat(Directory.GetFiles(imagesFolder, "*.jpeg"))
                    .Concat(Directory.GetFiles(imagesFolder, "*.png"))
                    .Concat(Directory.GetFiles(imagesFolder, "*.gif"))
                    .Concat(Directory.GetFiles(imagesFolder, "*.bmp"));

                int deletedCount = 0;

                foreach (string file in allFiles)
                {
                    string fileName = Path.GetFileName(file);

                    if (!usedImages.Contains(fileName))
                    {
                        try
                        {
                            File.Delete(file);
                            deletedCount++;
                        }
                        catch
                        {
                            // تجاهل أخطاء الحذف
                        }
                    }
                }

                return deletedCount;
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في تنظيف الصور: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// الحصول على إحصائيات الصور
        /// </summary>
        public ProductImagesStatistics GetProductImagesStatistics()
        {
            try
            {
                string imagesFolder = GetProductImagesFolder();

                // عدد المنتجات التي لها صور
                string queryWithImages = "SELECT COUNT(*) FROM Products WHERE ImagePath IS NOT NULL";
                int productsWithImages = Convert.ToInt32(ExecuteScalar(queryWithImages));

                // عدد المنتجات الكلي
                string queryTotal = "SELECT COUNT(*) FROM Products";
                int totalProducts = Convert.ToInt32(ExecuteScalar(queryTotal));

                // حجم مجلد الصور
                var directory = new DirectoryInfo(imagesFolder);
                long totalSize = directory.Exists
                    ? directory.GetFiles("*.*", SearchOption.TopDirectoryOnly).Sum(f => f.Length)
                    : 0;

                // عدد الملفات في المجلد
                int filesCount = directory.Exists
                    ? directory.GetFiles("*.*", SearchOption.TopDirectoryOnly).Length
                    : 0;

                return new ProductImagesStatistics
                {
                    TotalProducts = totalProducts,
                    ProductsWithImages = productsWithImages,
                    ProductsWithoutImages = totalProducts - productsWithImages,
                    TotalImagesFiles = filesCount,
                    TotalSizeInBytes = totalSize,
                    TotalSizeInMB = Math.Round((double)totalSize / (1024 * 1024), 2)
                };
            }
            catch (Exception ex)
            {
                throw new Exception($"خطأ في الحصول على إحصائيات الصور: {ex.Message}", ex);
            }
        }

        #endregion
    }

    #region Helper Classes

    /// <summary>
    /// إحصائيات صور المنتجات
    /// </summary>
    public class ProductImagesStatistics
    {
        public int TotalProducts { get; set; }
        public int ProductsWithImages { get; set; }
        public int ProductsWithoutImages { get; set; }
        public int TotalImagesFiles { get; set; }
        public long TotalSizeInBytes { get; set; }
        public double TotalSizeInMB { get; set; }

        public override string ToString()
        {
            return $@"
📊 إحصائيات الصور:
- إجمالي المنتجات: {TotalProducts}
- منتجات لها صور: {ProductsWithImages}
- منتجات بدون صور: {ProductsWithoutImages}
- عدد ملفات الصور: {TotalImagesFiles}
- حجم الصور: {TotalSizeInMB:F2} MB";
        }
    }

    #endregion
}