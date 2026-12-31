import { Route, Routes } from 'react-router-dom'
import { Layout } from './components/Layout.tsx'
import { About } from './pages/About.tsx'
import { Card } from './pages/Card.tsx'
import { Collection } from './pages/Collection.tsx'
import { Collections } from './pages/Collections.tsx'
import { Deck } from './pages/Deck.tsx'
import { Decks } from './pages/Decks.tsx'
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
                <Route path="about" element={<About />} />
                <Route path="collections" element={<Collections />} />
                <Route path="collections/:id" element={<Collection />} />

                {/* ⚠ Reachable, but deliberately not in the nav: the builder is the newest piece
                    here and the rest of the site ships without waiting on it. */}
                <Route path="decks" element={<Decks />} />
                <Route path="decks/:id" element={<Deck />} />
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
