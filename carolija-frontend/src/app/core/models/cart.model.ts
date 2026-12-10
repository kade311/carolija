export interface CartProduct {
  productId: number;
  productName: string;
  productPrice: number;
  available: boolean;
  stockQuantity: number;
  imageUrl?: string | null;
}

export interface CartItem {
  productId: number;
  quantity: number;
  product: CartProduct;
}

export interface Cart {
  items: CartItem[];
  total: number;
  itemCount: number;
}
