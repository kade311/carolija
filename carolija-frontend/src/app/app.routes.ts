import { Routes } from '@angular/router';
import { adminGuard } from './core/guards/admin.guard';
import { authGuard, guestGuard } from './core/guards/auth.guard';

const t = (title: string) => `${title} · Čarolija`;

export const routes: Routes = [
  { path: '', title: 'Čarolija — biljke iz našeg plastenika', loadComponent: () => import('./features/home/home.component').then(m => m.HomeComponent) },
  { path: 'login', title: t('Prijava'), canActivate: [guestGuard], loadComponent: () => import('./features/auth/login/login.component').then(m => m.LoginComponent) },
  { path: 'register', title: t('Registracija'), canActivate: [guestGuard], loadComponent: () => import('./features/auth/register/register.component').then(m => m.RegisterComponent) },
  { path: 'shop', title: t('Biljke'), loadComponent: () => import('./features/shop/shop.component').then(m => m.ShopComponent) },
  { path: 'products/:id', title: t('Biljka'), loadComponent: () => import('./features/shop/product-details/product-details.component').then(m => m.ProductDetailsComponent) },
  { path: 'cart', title: t('Košarica'), canActivate: [authGuard], loadComponent: () => import('./features/shop/cart/cart.component').then(m => m.CartComponent) },
  { path: 'checkout', title: t('Narudžba'), canActivate: [authGuard], loadComponent: () => import('./features/shop/checkout/checkout.component').then(m => m.CheckoutComponent) },
  { path: 'orders', title: t('Moje narudžbe'), canActivate: [authGuard], loadComponent: () => import('./features/shop/orders/orders.component').then(m => m.OrdersComponent) },
  { path: 'favorites', title: t('Favoriti'), canActivate: [authGuard], loadComponent: () => import('./features/shop/favorites/favorites.component').then(m => m.FavoritesComponent) },
  { path: 'profile', title: t('Moj profil'), canActivate: [authGuard], loadComponent: () => import('./features/profile/profile.component').then(m => m.ProfileComponent) },
  {
    path: 'admin',
    canActivate: [adminGuard],
    loadComponent: () => import('./features/admin/admin-layout/admin-layout.component').then(m => m.AdminLayoutComponent),
    children: [
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
      { path: 'dashboard', title: t('Admin · Pregled'), loadComponent: () => import('./features/admin/dashboard/dashboard.component').then(m => m.DashboardComponent) },
      { path: 'orders', title: t('Admin · Narudžbe'), loadComponent: () => import('./features/admin/admin-orders/admin-orders.component').then(m => m.AdminOrdersComponent) },
      { path: 'categories', title: t('Admin · Kategorije'), loadComponent: () => import('./features/admin/admin-categories/admin-categories.component').then(m => m.AdminCategoriesComponent) },
      { path: 'categories/manage', title: t('Admin · Nova kategorija'), loadComponent: () => import('./features/admin/admin-categories/category-manage/category-manage.component').then(m => m.CategoryManageComponent) },
      { path: 'categories/manage/:id', title: t('Admin · Uredi kategoriju'), loadComponent: () => import('./features/admin/admin-categories/category-manage/category-manage.component').then(m => m.CategoryManageComponent) },
      { path: 'product-manage/:catId', title: t('Admin · Nova biljka'), loadComponent: () => import('./features/admin/admin-products/product-manage/product-manage.component').then(m => m.ProductManageComponent) },
      { path: 'products/edit/:id', title: t('Admin · Uredi biljku'), loadComponent: () => import('./features/admin/admin-products/product-manage/product-manage.component').then(m => m.ProductManageComponent) },
      { path: 'products/images/:id', title: t('Admin · Slike'), loadComponent: () => import('./features/admin/admin-products/product-images/product-images.component').then(m => m.ProductImagesComponent) },
      { path: 'products/:id', title: t('Admin · Biljke'), loadComponent: () => import('./features/admin/admin-products/admin-products.component').then(m => m.AdminProductsComponent) }
    ]
  },
  { path: '**', redirectTo: '' }
];
