using System;
using System.ComponentModel;
using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Xps.Packaging;

namespace WarehouseSystem.Models
{
    // ✅ نموذج المنتج
    public class Product : INotifyPropertyChanged
    {
        private int _productId;
        private string _barcode;
        private string _productName;
        private decimal _referencePrice;
        private int _minimumStock;
        private int _currentStock;
        private DateTime _createdDate;
        private decimal _stockValue;
        private string _stockStatus;
        private string _imagePath;
        private BitmapImage _imageSource;

        public int ProductId
        {
            get => _productId;
            set { _productId = value; OnPropertyChanged(nameof(ProductId)); }
        }

        public string Barcode
        {
            get => _barcode;
            set { _barcode = value; OnPropertyChanged(nameof(Barcode)); }
        }

        public string ProductName
        {
            get => _productName;
            set { _productName = value; OnPropertyChanged(nameof(ProductName)); }
        }

        public decimal ReferencePrice
        {
            get => _referencePrice;
            set { _referencePrice = value; OnPropertyChanged(nameof(ReferencePrice)); }
        }

        public int MinimumStock
        {
            get => _minimumStock;
            set { _minimumStock = value; OnPropertyChanged(nameof(MinimumStock)); }
        }

        public int CurrentStock
        {
            get => _currentStock;
            set { _currentStock = value; OnPropertyChanged(nameof(CurrentStock)); }
        }

        public DateTime CreatedDate
        {
            get => _createdDate;
            set { _createdDate = value; OnPropertyChanged(nameof(CreatedDate)); }
        }

        public decimal StockValue
        {
            get => _stockValue;
            set { _stockValue = value; OnPropertyChanged(nameof(StockValue)); }
        }

        public string StockStatus
        {
            get => _stockStatus;
            set { _stockStatus = value; OnPropertyChanged(nameof(StockStatus)); }
        }

        public string ImagePath
        {
            get => _imagePath;
            set
            {
                _imagePath = value;
                OnPropertyChanged(nameof(ImagePath));
                OnPropertyChanged(nameof(HasImage));
                LoadImageSource();
            }
        }

        public BitmapImage ImageSource
        {
            get => _imageSource;
            set
            {
                _imageSource = value;
                OnPropertyChanged(nameof(ImageSource));
            }
        }

        public bool HasImage => !string.IsNullOrEmpty(_imagePath);
        public bool IsLowStock => CurrentStock <= MinimumStock;

        private void LoadImageSource()
        {
            if (string.IsNullOrEmpty(_imagePath))
            {
                ImageSource = null;
                return;
            }

            try
            {
                string imagesFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ProductImages");
                string fullPath = Path.Combine(imagesFolder, _imagePath);

                if (File.Exists(fullPath))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.UriSource = new Uri(fullPath, UriKind.Absolute);
                    bitmap.EndInit();
                    bitmap.Freeze();
                    ImageSource = bitmap;
                }
                else
                {
                    ImageSource = null;
                }
            }
            catch
            {
                ImageSource = null;
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    // ✅ نموذج تفاصيل فاتورة الشراء
    public class PurchaseInvoiceDetail : INotifyPropertyChanged
    {
        private int _detailId;
        private int _invoiceId;
        private int _productId;
        private string _productName;
        private string _barcode;
        private int _quantity;
        private decimal _unitPrice;
        private decimal _totalPrice;
        private string _imagePath;
        private BitmapImage _imageSource;

        public string ImagePath
        {
            get => _imagePath;
            set
            {
                _imagePath = value;
                OnPropertyChanged(nameof(ImagePath));
                OnPropertyChanged(nameof(HasImage));
                LoadImageSource();
            }
        }
        public BitmapImage ImageSource
        {
            get => _imageSource;
            private set
            {
                _imageSource = value;
                OnPropertyChanged(nameof(ImageSource));
            }
        }
        public bool HasImage => !string.IsNullOrEmpty(_imagePath);
        private void LoadImageSource()
        {
            if (string.IsNullOrEmpty(_imagePath))
            {
                ImageSource = null;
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
                    bitmap.DecodePixelWidth = 60; // حجم مناسب للداتا جريد
                    bitmap.EndInit();
                    bitmap.Freeze();
                    ImageSource = bitmap;
                }
                else
                {
                    ImageSource = null;
                }
            }
            catch
            {
                ImageSource = null;
            }
        }
        public int DetailId
        {
            get => _detailId;
            set { _detailId = value; OnPropertyChanged(nameof(DetailId)); }
        }

        public int InvoiceId
        {
            get => _invoiceId;
            set { _invoiceId = value; OnPropertyChanged(nameof(InvoiceId)); }
        }

        public int ProductId
        {
            get => _productId;
            set { _productId = value; OnPropertyChanged(nameof(ProductId)); }
        }

        public string ProductName
        {
            get => _productName;
            set { _productName = value; OnPropertyChanged(nameof(ProductName)); }
        }

        public string Barcode
        {
            get => _barcode;
            set { _barcode = value; OnPropertyChanged(nameof(Barcode)); }
        }

        public int Quantity
        {
            get => _quantity;
            set
            {
                _quantity = value;
                OnPropertyChanged(nameof(Quantity));
                UpdateTotalPrice();
            }
        }

        public decimal UnitPrice
        {
            get => _unitPrice;
            set
            {
                _unitPrice = value;
                OnPropertyChanged(nameof(UnitPrice));
                UpdateTotalPrice();
            }
        }

        public decimal TotalPrice
        {
            get => _totalPrice;
            set { _totalPrice = value; OnPropertyChanged(nameof(TotalPrice)); }
        }

        // ✅ خاصية المسار
       

        private void UpdateTotalPrice()
        {
            TotalPrice = Quantity * UnitPrice;
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    // ✅ نموذج تفاصيل فاتورة البيع
    public class SalesInvoiceDetail : INotifyPropertyChanged
    {
        private int _detailId;
        private int _invoiceId;
        private int _productId;
        private string _productName;
        private string _barcode;
        private int _quantity;
        private decimal _unitPrice;
        private decimal _totalPrice;
        private string _imagePath;
        private BitmapImage _imageSource;
        public string ImagePath
        {
            get => _imagePath;
            set
            {
                _imagePath = value;
                OnPropertyChanged(nameof(ImagePath));
                OnPropertyChanged(nameof(HasImage));
                LoadImageSource();
            }
        }

        public BitmapImage ImageSource
        {
            get => _imageSource;
            private set
            {
                _imageSource = value;
                OnPropertyChanged(nameof(ImageSource));
            }
        }

        public bool HasImage => !string.IsNullOrEmpty(_imagePath);

        private void LoadImageSource()
        {
            if (string.IsNullOrEmpty(_imagePath))
            {
                ImageSource = null;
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
                    ImageSource = bitmap;
                }
                else
                {
                    ImageSource = null;
                }
            }
            catch
            {
                ImageSource = null;
            }
        }

        public int DetailId
        {
            get => _detailId;
            set { _detailId = value; OnPropertyChanged(nameof(DetailId)); }
        }

        public int InvoiceId
        {
            get => _invoiceId;
            set { _invoiceId = value; OnPropertyChanged(nameof(InvoiceId)); }
        }

        public int ProductId
        {
            get => _productId;
            set { _productId = value; OnPropertyChanged(nameof(ProductId)); }
        }

        public string ProductName
        {
            get => _productName;
            set { _productName = value; OnPropertyChanged(nameof(ProductName)); }
        }

        public string Barcode
        {
            get => _barcode;
            set { _barcode = value; OnPropertyChanged(nameof(Barcode)); }
        }

        public int Quantity
        {
            get => _quantity;
            set
            {
                _quantity = value;
                OnPropertyChanged(nameof(Quantity));
                UpdateTotalPrice();
            }
        }

        public decimal UnitPrice
        {
            get => _unitPrice;
            set
            {
                _unitPrice = value;
                OnPropertyChanged(nameof(UnitPrice));
                UpdateTotalPrice();
            }
        }

        public decimal TotalPrice
        {
            get => _totalPrice;
            set { _totalPrice = value; OnPropertyChanged(nameof(TotalPrice)); }
        }

        // ✅ خاصية المسار
   

        private void UpdateTotalPrice()
        {
            TotalPrice = Quantity * UnitPrice;
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    // نموذج المورد
    public class Supplier : INotifyPropertyChanged
    {
        private int _supplierId;
        private string _supplierName;
        private string _phone;
        private string _address;
        private DateTime _createdDate;

        public int SupplierId
        {
            get => _supplierId;
            set { _supplierId = value; OnPropertyChanged(nameof(SupplierId)); }
        }

        public string SupplierName
        {
            get => _supplierName;
            set { _supplierName = value; OnPropertyChanged(nameof(SupplierName)); }
        }

        public string Phone
        {
            get => _phone;
            set { _phone = value; OnPropertyChanged(nameof(Phone)); }
        }

        public string Address
        {
            get => _address;
            set { _address = value; OnPropertyChanged(nameof(Address)); }
        }

        public DateTime CreatedDate
        {
            get => _createdDate;
            set { _createdDate = value; OnPropertyChanged(nameof(CreatedDate)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    // نموذج العميل
    public class Customer : INotifyPropertyChanged
    {
        private int _customerId;
        private string _customerName;
        private string _phone;
        private string _address;
        private DateTime _createdDate;

        public int CustomerId
        {
            get => _customerId;
            set { _customerId = value; OnPropertyChanged(nameof(CustomerId)); }
        }

        public string CustomerName
        {
            get => _customerName;
            set { _customerName = value; OnPropertyChanged(nameof(CustomerName)); }
        }

        public string Phone
        {
            get => _phone;
            set { _phone = value; OnPropertyChanged(nameof(Phone)); }
        }

        public string Address
        {
            get => _address;
            set { _address = value; OnPropertyChanged(nameof(Address)); }
        }

        public DateTime CreatedDate
        {
            get => _createdDate;
            set { _createdDate = value; OnPropertyChanged(nameof(CreatedDate)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    // نموذج فاتورة الشراء
    public class PurchaseInvoice : INotifyPropertyChanged
    {
        private int _invoiceId;
        private string _invoiceNumber;
        private int _supplierId;
        private string _supplierName;
        private DateTime _invoiceDate;
        private decimal _totalAmount;
        private string _notes;
        private DateTime _createdDate;

        public int InvoiceId
        {
            get => _invoiceId;
            set { _invoiceId = value; OnPropertyChanged(nameof(InvoiceId)); }
        }

        public string InvoiceNumber
        {
            get => _invoiceNumber;
            set { _invoiceNumber = value; OnPropertyChanged(nameof(InvoiceNumber)); }
        }

        public int SupplierId
        {
            get => _supplierId;
            set { _supplierId = value; OnPropertyChanged(nameof(SupplierId)); }
        }

        public string SupplierName
        {
            get => _supplierName;
            set { _supplierName = value; OnPropertyChanged(nameof(SupplierName)); }
        }

        public DateTime InvoiceDate
        {
            get => _invoiceDate;
            set { _invoiceDate = value; OnPropertyChanged(nameof(InvoiceDate)); }
        }

        public decimal TotalAmount
        {
            get => _totalAmount;
            set { _totalAmount = value; OnPropertyChanged(nameof(TotalAmount)); }
        }

        public string Notes
        {
            get => _notes;
            set { _notes = value; OnPropertyChanged(nameof(Notes)); }
        }

        public DateTime CreatedDate
        {
            get => _createdDate;
            set { _createdDate = value; OnPropertyChanged(nameof(CreatedDate)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    // نموذج حركة المخزون
    public class StockMovement : INotifyPropertyChanged
    {
        private int _movementId;
        private int _productId;
        private string _productName;
        private string _movementType;
        private int _quantity;
        private decimal? _unitCost;
        private int _remainingQuantity;
        private int? _referenceId;
        private string _referenceType;
        private DateTime _movementDate;

        public int MovementId
        {
            get => _movementId;
            set { _movementId = value; OnPropertyChanged(nameof(MovementId)); }
        }

        public int ProductId
        {
            get => _productId;
            set { _productId = value; OnPropertyChanged(nameof(ProductId)); }
        }

        public string ProductName
        {
            get => _productName;
            set { _productName = value; OnPropertyChanged(nameof(ProductName)); }
        }

        public string MovementType
        {
            get => _movementType;
            set { _movementType = value; OnPropertyChanged(nameof(MovementType)); }
        }

        public int Quantity
        {
            get => _quantity;
            set { _quantity = value; OnPropertyChanged(nameof(Quantity)); }
        }

        public decimal? UnitCost
        {
            get => _unitCost;
            set { _unitCost = value; OnPropertyChanged(nameof(UnitCost)); }
        }

        public int RemainingQuantity
        {
            get => _remainingQuantity;
            set { _remainingQuantity = value; OnPropertyChanged(nameof(RemainingQuantity)); }
        }

        public int? ReferenceId
        {
            get => _referenceId;
            set { _referenceId = value; OnPropertyChanged(nameof(ReferenceId)); }
        }

        public string ReferenceType
        {
            get => _referenceType;
            set { _referenceType = value; OnPropertyChanged(nameof(ReferenceType)); }
        }

        public DateTime MovementDate
        {
            get => _movementDate;
            set { _movementDate = value; OnPropertyChanged(nameof(MovementDate)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    // نموذج فاتورة البيع
    public class SalesInvoice : INotifyPropertyChanged
    {
        private int _invoiceId;
        private string _invoiceNumber;
        private int _customerId;
        private string _customerName;
        private DateTime _invoiceDate;
        private decimal _totalAmount;
        private string _notes;
        private DateTime _createdDate;

        public int InvoiceId
        {
            get => _invoiceId;
            set { _invoiceId = value; OnPropertyChanged(nameof(InvoiceId)); }
        }

        public string InvoiceNumber
        {
            get => _invoiceNumber;
            set { _invoiceNumber = value; OnPropertyChanged(nameof(InvoiceNumber)); }
        }

        public int CustomerId
        {
            get => _customerId;
            set { _customerId = value; OnPropertyChanged(nameof(CustomerId)); }
        }

        public string CustomerName
        {
            get => _customerName;
            set { _customerName = value; OnPropertyChanged(nameof(CustomerName)); }
        }

        public DateTime InvoiceDate
        {
            get => _invoiceDate;
            set { _invoiceDate = value; OnPropertyChanged(nameof(InvoiceDate)); }
        }

        public decimal TotalAmount
        {
            get => _totalAmount;
            set { _totalAmount = value; OnPropertyChanged(nameof(TotalAmount)); }
        }

        public string Notes
        {
            get => _notes;
            set { _notes = value; OnPropertyChanged(nameof(Notes)); }
        }

        public DateTime CreatedDate
        {
            get => _createdDate;
            set { _createdDate = value; OnPropertyChanged(nameof(CreatedDate)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}