export interface Category {
  categoryID: number;
  categoryName: string;
  categoryDescription?: string;
  imageUrl?: string;
  isDeleted: boolean;
  productCount?: number;
  availableProductCount?: number;
}
