import { Route, Routes } from 'react-router-dom'
import { Layout } from './components/Layout.tsx'
import { About } from './pages/About.tsx'
import { Account } from './pages/Account.tsx'
import { Card } from './pages/Card.tsx'
import { Collection } from './pages/Collection.tsx'
import { Collections } from './pages/Collections.tsx'
import { Deck } from './pages/Deck.tsx'
import { Decks } from './pages/Decks.tsx'
import { Cards } from './pages/Cards.tsx'
import { ConfirmEmail } from './pages/ConfirmEmail.tsx'
import { ForgotPassword } from './pages/ForgotPassword.tsx'
import { Help } from './pages/Help.tsx'
import { Home } from './pages/Home.tsx'
import { NotFound } from './pages/NotFound.tsx'
import { Register } from './pages/Register.tsx'
import { ResetPassword } from './pages/ResetPassword.tsx'
import { SignIn } from './pages/SignIn.tsx'
import { Spoilers } from './pages/Spoilers.tsx'

export function App() {
    return (
        <Routes>
            <Route element={<Layout />}>
                <Route index element={<Home />} />
                <Route path="cards" element={<Cards />} />
                <Route path="cards/:id" element={<Card />} />
                <Route path="spoilers" element={<Spoilers />} />
                <Route path="about" element={<About />} />
                <Route path="help" element={<Help />} />
                <Route path="collections" element={<Collections />} />
                <Route path="collections/:id" element={<Collection />} />

                <Route path="decks" element={<Decks />} />
                <Route path="decks/:id" element={<Deck />} />
                <Route path="account" element={<Account />} />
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
