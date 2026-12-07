// Jedno miejsce z kontami testowymi. Hasła można nadpisać zmiennymi środowiskowymi –
// w prawdziwym projekcie przychodzą właśnie stamtąd (np. z sekretów CI), a nie z kodu.
// `process.env.ADMIN_PASSWORD ?? 'admin123'` = „weź zmienną środowiskową, a jeśli jej nie ma, to 'admin123'”.
export type User = {
  login: string;
  password: string;
  /** Plik z zapisaną sesją (storageState), tworzony przez tests/auth.setup.ts. */
  storageState: string;
};

export const users: { admin: User; viewer: User } = {
  admin: {
    login: 'admin',
    password: process.env.ADMIN_PASSWORD ?? 'admin123',
    storageState: '.auth/admin.json',
  },
  viewer: {
    login: 'viewer',
    password: process.env.VIEWER_PASSWORD ?? 'viewer123',
    storageState: '.auth/viewer.json',
  },
};
