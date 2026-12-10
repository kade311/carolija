export interface UserProfile {
  email: string;
  firstName: string;
  lastName: string;
  fullName: string;
  avatarUrl?: string | null;
  hasPassword: boolean;
  memberSince: string;
  address: string;
  city: string;
  postalCode: string;
  phone: string;
  deliveryNote?: string | null;
  newsletterOptIn: boolean;
  stats: { orderCount: number; totalSpent: number; favoriteCount: number };
}

export interface ProfileUpdate {
  firstName: string;
  lastName: string;
  address: string;
  city: string;
  postalCode: string;
  phone: string;
  deliveryNote: string;
  newsletterOptIn: boolean;
}
