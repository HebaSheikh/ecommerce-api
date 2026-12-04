# Admin dashboard

React + TypeScript (Vite) app for the E-Commerce API in the parent folder: customer storefront and admin dashboard.

```bash
npm install
npm run dev       # http://localhost:5173, proxies /api to http://localhost:5142
npm test          # Vitest + Testing Library
npm run lint
npm run build
```

Set `API_TARGET` to point the dev and preview servers at a different API address. Customers register in the app; admin accounts see the dashboard. See the root README for how to start the API and create the admin.
