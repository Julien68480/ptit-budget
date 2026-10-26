import { Ionicons } from '@expo/vector-icons';
import { ReactElement } from 'react';
import { ActivityIndicator, FlatList, RefreshControl, StyleSheet, Text, View } from 'react-native';
import { MessageErreur } from './MessageErreur';
import { couleurs } from './theme';

type Props<T> = {
  donnees: T[] | null;
  erreur: string | null;
  chargement: boolean;
  actualiser: () => void;
  rendu: (element: T) => ReactElement;
  messageVide: string;
  bandeau?: ReactElement;   // affiché en haut de la liste quand il n'y a pas d'erreur (ex. hors ligne)
};

// Liste commune aux écrans : roue au premier chargement, bandeau d'erreur, message si vide,
// et « tirer vers le bas pour actualiser ».
export function Liste<T extends { id: string }>({ donnees, erreur, chargement, actualiser, rendu, messageVide, bandeau }: Props<T>) {
  if (chargement && donnees === null) {
    return <ActivityIndicator style={styles.roue} size="large" color={couleurs.primaire} />;
  }

  return (
    <FlatList
      data={donnees ?? []}
      keyExtractor={(element) => element.id}
      renderItem={({ item }) => rendu(item)}
      contentContainerStyle={styles.contenu}
      refreshControl={<RefreshControl refreshing={chargement} onRefresh={actualiser} colors={[couleurs.primaire]} />}
      ListHeaderComponent={erreur ? <MessageErreur message={erreur} /> : bandeau}
      ListEmptyComponent={
        erreur ? undefined : (
          <View style={styles.vide}>
            <Ionicons name="checkmark-done-circle-outline" size={48} color={couleurs.texteDiscret} />
            <Text style={styles.texteVide}>{messageVide}</Text>
          </View>
        )
      }
    />
  );
}

const styles = StyleSheet.create({
  roue: { marginTop: 48 },
  contenu: { padding: 20, gap: 12 },
  vide: { alignItems: 'center', marginTop: 48, gap: 12 },
  texteVide: { color: couleurs.texteDiscret, fontSize: 15, textAlign: 'center' },
});
