export type OrderStatus = 'Pending' | 'Approved' | 'Shipped' | 'Delivered' | 'Canceled';

export interface OrderItem {
  productId: number;
  productName: string;
  variantName?: string | null;
  quantity: number;
  price: number;
  imageUrl?: string | null;
}

export interface Order {
  orderId: number;
  orderDate: string;
  updatedAt?: string | null;
  totalAmount: number;
  status: OrderStatus;
  customerName: string;
  address: string;
  city: string;
  postalCode: string;
  phone: string;
  note?: string | null;
  userEmail?: string;
  items: OrderItem[];
}

export interface CheckoutRequest {
  customerName: string;
  address: string;
  city: string;
  postalCode: string;
  phone: string;
  note: string;
  saveToProfile: boolean;
}

export interface AdminSummary {
  revenue: number;
  pendingOrders: number;
  totalOrders: number;
  statusCounts: { status: OrderStatus; count: number }[];
  monthlyRevenue: { month: string; revenue: number; orders: number }[];
  topProducts: { productId: number; productName: string; quantity: number; revenue: number }[];
  criticalStock: { productId: number; productName: string; categoryId: number; stockQuantity: number }[];
  productCount: number;
  availableProductCount: number;
  totalUnitsInStock: number;
  categoryCount: number;
  customerCount: number;
}
