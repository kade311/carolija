import { ProductImage } from './productimage.model';

export type LightRequirement = 'Direct' | 'Indirect' | 'Low';
export type WateringRequirement = 'Low' | 'Moderate' | 'High';

export interface ProductVariant {
  id: number;
  name: string;
  price: number;
  stockQuantity: number;
}

export interface Product {
  productId: number;
  categoryID: number;
  categoryName?: string;
  productName: string;
  productDescription?: string;
  productPrice: number;
  available: boolean;
  lightRequirement: LightRequirement | string;
  wateringRequirement: WateringRequirement | string;
  isPetFriendly: boolean;
  stockQuantity: number;
  createdAt: string;
  productImages?: ProductImage[];
  variants?: ProductVariant[];
}

export interface ProductFilters {
  categoryId?: number | null;
  search?: string;
  minPrice?: number | null;
  maxPrice?: number | null;
  sortBy?: string;
  lightRequirement?: string;
  wateringRequirement?: string;
  petFriendly?: boolean;
  inStock?: boolean;
  pageNumber: number;
  pageSize: number;
}
