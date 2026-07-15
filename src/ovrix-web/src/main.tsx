import { StrictMode, type ReactNode } from 'react'
import { createRoot } from 'react-dom/client'
import { HashRouter, Routes, Route, Navigate } from 'react-router-dom'
import './index.css'
import { AuthProvider, useAuth } from './auth'
import App from './App'
import Login from './pages/Login'
import Pos from './pages/Pos'
import Products from './pages/Products'
import Inventory from './pages/Inventory'
import Sales from './pages/Sales'
import Accounting from './pages/Accounting'
import Purchasing from './pages/Purchasing'
import Production from './pages/Production'
import Vouchers from './pages/Vouchers'
import Tax from './pages/Tax'
import Audit from './pages/Audit'

function Protected({ children }: { children: ReactNode }) {
  const { session } = useAuth()
  return session ? <>{children}</> : <Navigate to="/login" replace />
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <AuthProvider>
      <HashRouter>
        <Routes>
          <Route path="/login" element={<Login />} />
          <Route element={<Protected><App /></Protected>}>
            <Route index element={<Pos />} />
            <Route path="products" element={<Products />} />
            <Route path="inventory" element={<Inventory />} />
            <Route path="sales" element={<Sales />} />
            <Route path="purchasing" element={<Purchasing />} />
            <Route path="production" element={<Production />} />
            <Route path="accounting" element={<Accounting />} />
            <Route path="vouchers" element={<Vouchers />} />
            <Route path="tax" element={<Tax />} />
            <Route path="audit" element={<Audit />} />
          </Route>
        </Routes>
      </HashRouter>
    </AuthProvider>
  </StrictMode>,
)
