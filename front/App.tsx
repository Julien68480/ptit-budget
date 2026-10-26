import { StatusBar } from 'expo-status-bar';
import { useEffect, useState } from 'react';
import { quandSessionExpiree } from './src/adapters/api';
import { seDeconnecter } from './src/adapters/connexion';
import { Session } from './src/domain/session';
import { Connexion } from './src/ecrans/Connexion';
import { MesTaches } from './src/ecrans/enfant/MesTaches';
import { TachesAValider } from './src/ecrans/parent/TachesAValider';

// Point d'entrée : pas de session → écran de connexion ; sinon l'écran d'accueil du rôle
// (rôle renvoyé par le login) : enfant → ses tâches, parent → tâches à valider.
export default function App() {
  const [session, setSession] = useState<Session | null>(null);

  // Une 401 pendant un appel (token expiré) ramène à l'écran de connexion, quel que soit l'écran.
  useEffect(() => quandSessionExpiree(() => setSession(null)), []);

  function deconnexion() {
    seDeconnecter();
    setSession(null);
  }

  return (
    <>
      {session === null && <Connexion surConnexion={setSession} />}
      {session?.role === 'Enfant' && <MesTaches utilisateurId={session.id} surDeconnexion={deconnexion} />}
      {session?.role === 'Parent' && <TachesAValider utilisateurId={session.id} surDeconnexion={deconnexion} />}
      {/* texte de la barre d'état en blanc sur le bandeau violet, en sombre sur l'écran de connexion */}
      <StatusBar style={session ? 'light' : 'dark'} />
    </>
  );
}
