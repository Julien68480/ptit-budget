import { StatusBar } from 'expo-status-bar';
import { useEffect, useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { quandSessionExpiree } from './src/adapters/api';
import { seDeconnecter } from './src/adapters/connexion';
import { Session } from './src/domain/session';
import { Connexion } from './src/ecrans/Connexion';

// Point d'entrée : pas de session → écran de connexion ; sinon les écrans du rôle (provisoires).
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
      {session === null ? (
        <Connexion surConnexion={setSession} />
      ) : (
        <View style={styles.conteneur}>
          <Text style={styles.texte}>Connecté en tant que {session.role === 'Parent' ? 'parent' : 'enfant'}</Text>
          <Pressable onPress={deconnexion}>
            <Text style={styles.lien}>Se déconnecter</Text>
          </Pressable>
        </View>
      )}
      <StatusBar style="auto" />
    </>
  );
}

const styles = StyleSheet.create({
  conteneur: { flex: 1, alignItems: 'center', justifyContent: 'center', backgroundColor: '#fff' },
  texte: { fontSize: 20, marginBottom: 16 },
  lien: { color: '#2e7d32', fontSize: 16 },
});
