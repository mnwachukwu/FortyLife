import { Route, Routes } from 'react-router-dom'
import { Layout } from './components/Layout.tsx'
import { Card } from './pages/Card.tsx'
import { Cards } from './pages/Cards.tsx'
import { ConfirmEmail } from './pages/ConfirmEmail.tsx'
import { ForgotPassword } from './pages/ForgotPassword.tsx'
import { Home } from './pages/Home.tsx'
import { NotFound } from './pages/NotFound.tsx'
import { Register } from './pages/Register.tsx'
import { ResetPassword } from './pages/ResetPassword.tsx'
import { SignIn } from './pages/SignIn.tsx'

export function App() {
    return (
        <Routes>
            <Route element={<Layout />}>
                <Route index element={<Home />} />
                <Route path="cards" element={<Cards />} />
                <Route path="cards/:id" element={<Card />} />
                <Route path="sign-in" element={<SignIn />} />
                <Route path="register" element={<Register />} />
                <Route path="confirm-email" element={<ConfirmEmail />} />
                <Route path="forgot-password" element={<ForgotPassword />} />
                <Route path="reset-password" element={<ResetPassword />} />
                <Route path="*" element={<NotFound />} />
            </Route>
        </Routes>
    )
}
