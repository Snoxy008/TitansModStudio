using System;
using UnityEngine;

namespace CustomContent
{
    // Formats des fichiers JSON des packs (lus avec JsonUtility).
    // Les valeurs écrites ici sont celles par défaut si la clé est absente du fichier.

    /// <summary>Characters/&lt;dossier&gt;/character.json</summary>
    [Serializable]
    public class CharacterDef
    {
        public string name = "";          // Nom affiché (ex: "Nova")
        public string @base = "Jinx";     // Personnage de base : Jinx, Raven ou Starfire
        public string age = "";           // OBLIGATOIRE, 18 ou plus
        public string breastSize = "";
        public string crime = "";
        public bool isNew = true;         // Affiche "NEW!" dans la sélection
        public bool renameInTexts = true; // Remplace le nom du perso de base dans les textes du jeu
    }

    /// <summary>Skins/&lt;dossier&gt;/skin.json</summary>
    [Serializable]
    public class SkinDef
    {
        public string name = "";
        public string description = "";
        public bool enabled = true;
    }

    /// <summary>Accessories/&lt;dossier&gt;/accessory.json</summary>
    [Serializable]
    public class AccessoryDef
    {
        public string name = "";              // Nom dans le menu (unique)
        public string character = "*";        // "Jinx", "Raven", "Starfire", un perso custom, ou "*" pour tous
        public string tab = "Hats";           // Hats, Tops, Bottoms, Underwear, Accessories, Toys
        public int cost = 0;                  // 0 = gratuit et déjà possédé, sinon à acheter dans la boutique
        public string image = "image.png";
        public string attachTo = "head";      // Nom (ou fin de chemin) de l'objet du perso auquel l'accrocher
        public Vector2 position = Vector2.zero; // Décalage local (unités du jeu, ~61 px = 1 unité)
        public float scale = 1f;
        public float rotation = 0f;
        public float pixelsPerUnit = 0f;      // 0 = même résolution que le sprite auquel il est accroché
        public string sortLike = "";          // Copier l'ordre d'affichage d'un objet existant (ex: "Cat Ears")
        public int sortingOrderOffset = 1;    // Ajouté à l'ordre copié (plus grand = devant)
        public string lewdness = "Generic";   // Réaction du perso : None, Generic, Lewd
        public bool flipX = false;
    }
}
