import { LoginResponse, User } from '../core/auth/models/auth.models';

export const customer: User = {
  id: '7',
  fullName: 'Sara Ali',
  email: 'sara@example.com',
  emailConfirmed: true,
  phoneNumber: '+201012345678',
  language: 'en',
  roles: ['Customer'],
  permissions: [],
};

export const productManager: User = {
  ...customer,
  id: '8',
  roles: ['ProductManager'],
  permissions: ['dashboard.read', 'products.read', 'categories.manage'],
};

export const loginAs = (user: User, accessToken = 'token-1'): LoginResponse => ({
  accessToken,
  user,
});
