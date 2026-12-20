using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// The cards on the Story room's wall. The room model has twelve of them,
    /// one in every place. This hides those that are not up and hangs the
    /// others where the simulation says they are. It decides nothing itself.
    /// </summary>
    public sealed class CardWallView : MonoBehaviour
    {
        const float SlideSpeed = 6f; // units a second, over a wall about four wide

        // A card is a sheet and the two lines written on it.
        sealed class Sheet
        {
            public Transform[] Parts;
            public Vector3[] At;
            public Vector3 Off;
            public bool Up;
            public VelvetCharacter Driver;
        }

        readonly Sheet[] _sheets = new Sheet[CardWall.Places];
        CardWall _cards;

        /// <summary>Hangs the cards on the board in this room, or returns null when there is no board or nothing to hang.</summary>
        public static CardWallView Create(Transform room, CardWall cards)
        {
            var board = room != null && cards != null ? room.Find("Pitch board") : null;
            if (board == null)
                return null;
            var view = board.gameObject.AddComponent<CardWallView>();
            view._cards = cards;
            for (int i = 0; i < CardWall.Places; i++)
            {
                var parts = new[] { board.Find(Numbered("Beat", i)), board.Find(Numbered("Pencil", i * 2)), board.Find(Numbered("Pencil", i * 2 + 1)) };
                view._sheets[i] = new Sheet { Parts = parts, At = System.Array.ConvertAll(parts, part => part.position) };
            }
            view.Hang(snap: true);
            return view;
        }

        static string Numbered(string name, int number) => number == 0 ? name : $"{name}.{number:000}";

        /// <summary>The card with this number, as it hangs now. Null when it is not up.</summary>
        public Transform SheetOf(int number) => _sheets[number].Up ? _sheets[number].Parts[0] : null;

        /// <summary>The middle of one place on the board.</summary>
        public Vector3 PlaceAt(int place) => _sheets[place].At[0];

        public void Carry(VelvetCharacter actor, Card card, bool pin)
        {
            var sheet = _sheets[card.Number];
            sheet.Driver = actor;
            actor.HandleCard(pin, sheet.Parts[0].position, PlaceAt(card.Place));
        }

        void LateUpdate() => Hang(snap: false);

        void Hang(bool snap)
        {
            for (int i = 0; i < _sheets.Length; i++)
            {
                var sheet = _sheets[i];
                Card card = null;
                for (int j = 0; j < _cards.All.Count; j++)
                    if (_cards.All[j].Number == i)
                        card = _cards.All[j];
                bool isNew = card != null && !sheet.Up;
                sheet.Up = card != null;
                if (card != null)
                {
                    Vector3 off = PlaceAt(card.Place) - sheet.At[0];
                    if (sheet.Driver != null && sheet.Driver.CarryingCard)
                        sheet.Off = sheet.Driver.CardPoint - sheet.At[0];
                    else
                    {
                        sheet.Driver = null;
                        sheet.Off = snap || isNew ? off : Vector3.MoveTowards(sheet.Off, off, SlideSpeed * Time.deltaTime);
                    }
                }
                for (int part = 0; part < sheet.Parts.Length; part++)
                {
                    sheet.Parts[part].gameObject.SetActive(sheet.Up);
                    sheet.Parts[part].position = sheet.At[part] + sheet.Off;
                }
            }
        }
    }
}
