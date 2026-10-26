import { Ionicons } from '@expo/vector-icons';
import { useState } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import { ErreurApi } from '../adapters/api';
import { seConnecter } from '../adapters/connexion';
import { Session } from '../domain/session';
import { MessageErreur } from '../ui/MessageErreur';
import { arrondi, couleurs } from '../ui/theme';

type Props = { surConnexion: (session: Session) => void };

// Écran « Connexion » de la maquette.
export function Connexion({ surConnexion }: Props) {
  const [pseudo, setPseudo] = useState('');
  const [mdp, setMdp] = useState('');
  const [mdpVisible, setMdpVisible] = useState(false);   // bouton « œil » : afficher/masquer la saisie
  const [erreur, setErreur] = useState<string | null>(null);
  const [identifiantsRefuses, setIdentifiantsRefuses] = useState(false);   // 401 : champs bordés de rouge
  const [enCours, setEnCours] = useState(false);

  async function valider() {
    setErreur(null);
    setIdentifiantsRefuses(false);
    setEnCours(true);
    try {
      surConnexion(await seConnecter(pseudo.trim(), mdp));
    } catch (e) {
      // Message de l'API (401 « Pseudo ou mot de passe incorrect », 429 trop d'essais…) ou réseau.
      setErreur(e instanceof ErreurApi ? e.message : 'Erreur inattendue.');
      setIdentifiantsRefuses(e instanceof ErreurApi && e.statut === 401);
    } finally {
      setEnCours(false);
    }
  }

  // Dès que l'utilisateur corrige sa saisie, l'erreur précédente n'a plus de sens : on l'efface.
  function modifier(setter: (valeur: string) => void) {
    return (valeur: string) => {
      setter(valeur);
      setErreur(null);
      setIdentifiantsRefuses(false);
    };
  }

  const peutValider = pseudo.trim() !== '' && mdp !== '' && !enCours;

  return (
    <View style={styles.conteneur}>
      <View style={styles.logo}>
        <Ionicons name="people-outline" size={34} color="#fff" />
      </View>
      <Text style={styles.titre}>P'tit Budget</Text>

      {/* La maquette dit « Prénom », mais l'API attend le pseudo (julien, arya, hanae) :
          libellé fidèle à ce qu'il faut vraiment taper. */}
      <Text style={styles.libelle}>Pseudo</Text>
      <TextInput
        style={[styles.champ, identifiantsRefuses && styles.champEnErreur]}
        placeholder="Pseudo"
        placeholderTextColor={couleurs.texteDiscret}
        value={pseudo}
        onChangeText={modifier(setPseudo)}
        autoCapitalize="none"      // sinon le clavier met une majuscule au pseudo
        autoCorrect={false}
      />

      <Text style={styles.libelle}>Mot de passe</Text>
      <View style={[styles.champMdp, identifiantsRefuses && styles.champEnErreur]}>
        <TextInput
          style={styles.saisieMdp}
          placeholder="Mot de passe"
          placeholderTextColor={couleurs.texteDiscret}
          value={mdp}
          onChangeText={modifier(setMdp)}
          secureTextEntry={!mdpVisible}   // masqué tant que l'œil n'est pas activé
          autoCapitalize="none"
          autoCorrect={false}
          onSubmitEditing={() => peutValider && valider()}
        />
        <Pressable
          onPress={() => setMdpVisible(!mdpVisible)}
          hitSlop={10}                                   // zone tactile agrandie autour de la petite icône
          accessibilityLabel={mdpVisible ? 'Masquer le mot de passe' : 'Afficher le mot de passe'}
        >
          <Ionicons name={mdpVisible ? 'eye-outline' : 'eye-off-outline'} size={22} color={couleurs.texteDiscret} />
        </Pressable>
      </View>

      {erreur && <MessageErreur message={erreur} />}

      <Pressable
        style={[styles.bouton, !peutValider && styles.boutonInactif]}
        onPress={valider}
        disabled={!peutValider}
      >
        {enCours ? <ActivityIndicator color="#fff" /> : <Text style={styles.texteBouton}>Connexion</Text>}
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  conteneur: { flex: 1, justifyContent: 'center', padding: 24, backgroundColor: couleurs.fond },
  logo: {
    alignSelf: 'center', width: 64, height: 64, borderRadius: 16,
    backgroundColor: couleurs.primaire, alignItems: 'center', justifyContent: 'center',
  },
  titre: { fontSize: 26, fontWeight: 'bold', color: couleurs.texte, textAlign: 'center', marginTop: 16, marginBottom: 40 },
  libelle: { fontSize: 13, fontWeight: '600', color: couleurs.texte, marginBottom: 8 },
  champ: {
    backgroundColor: couleurs.surface, borderWidth: 1, borderColor: couleurs.bordure, borderRadius: arrondi,
    paddingHorizontal: 14, height: 48, fontSize: 16, color: couleurs.texte, marginBottom: 20,
  },
  champMdp: {
    flexDirection: 'row', alignItems: 'center',
    backgroundColor: couleurs.surface, borderWidth: 1, borderColor: couleurs.bordure, borderRadius: arrondi,
    paddingHorizontal: 14, height: 48, marginBottom: 20,
  },
  saisieMdp: { flex: 1, fontSize: 16, color: couleurs.texte },
  champEnErreur: { borderColor: couleurs.erreur },
  bouton: { backgroundColor: couleurs.primaire, borderRadius: arrondi, height: 48, alignItems: 'center', justifyContent: 'center' },
  boutonInactif: { opacity: 0.5 },
  texteBouton: { color: '#fff', fontSize: 16, fontWeight: '600' },
});
