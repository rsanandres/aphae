using System;
using Aphae.Core;
using UnityEngine;
using static Aphae.Core.PoolTopic;

namespace Aphae.Game
{
    public sealed partial class CornerLife
    {
        int _talker = -1;
        Vector2 _anchor;
        float _talkAge;
        string _caption;
        bool _choosing;
        CornerPicture _askAbout;
        byte _offerId;
        CornerTalk.Offer _offer;
        PoolTopic _topic;
        internal byte ChoiceId => _choosing ? _offerId : (byte)0;

        void CloseTalk()
        {
            _talker = -1;
            _choosing = false;
        }

        void Ask()
        {
            _talker = _pressed;
            _anchor = HitCentre(_talker);
            _offer = _room.Talk.Ask(_talker);
            _caption = _offer.Caption;
            _askAbout = _pictures.Front;
            if (_askAbout != null && _askAbout.Includes(_talker) && _offer.First == Fine &&
                _cast[_talker].Agent.UsingObject?.Type != OfficeObject.ConfessionBooth)
                _caption = "That picture?\nYou okay?";
            else _askAbout = null;
            _offerId = (byte)(_offerId % 255 + 1);
            _choosing = true;
            _talkAge = 0;
        }

        void Answer(bool second)
        {
            int hour = DateTime.Now.Hour;
            if (_askAbout != null && !second)
            {
                bool wary = Uneasy(_askAbout, _talker);
                _topic = wary ? Cross : Fine;
                _caption = _cast[_talker].Agent.Id switch
                {
                    "alice" => wary ? "Oh, put that one away, dear." : "May I have a copy, dear?",
                    "bob" => wary ? "Can we skip that one?" : "Huh. I’d keep it.",
                    "clara" => wary ? "I’d rather sing you something." : "Oh, can we take another?",
                    "dave" => wary ? "Turn it round." : "That one can stay.",
                    _ => wary ? "Can we cover my bit?" : "Look! There I am!"
                };
            }
            else (_topic, _caption) = _room.Talk.Answer(_offer, second && _askAbout == null,
                hour < 7 || hour >= 22, Performing);
            _choosing = false;
            _talkAge = 0;
        }

        void DirectTalk(float delta)
        {
            if (_talker < 0) return;
            _talkAge += delta;
            if (_talkAge >= (_choosing ? 5 : CornerTalk.ReplySeconds)) { CloseTalk(); return; }
            var who = _cast[_talker];
            var toward = who.FocusPoint + Vector3.back;
            Gesture gesture = Gesture.Reach;
            if (!_choosing)
            {
                gesture = _topic switch
                {
                    Threw or Landed or Party or Serve => Gesture.Bounce,
                    Woken or Soaked or Bottle or Catch or TooMuch or Stung => Gesture.Flinch,
                    Rejected or Sleep => Gesture.Lean,
                    Wary or Left or Busy or Cross or Poked => Gesture.Refuse,
                    Hit or Truce or Friend or Fine => Gesture.Wave,
                    Habit when who.Agent.Id == "emma" => Gesture.Reach,
                    Habit when who.Agent.Id is "clara" or "bob" => Gesture.Bounce,
                    Habit => Gesture.Wave,
                    _ => Gesture.Reach
                };
                if (_talkAge > 4.7f || gesture == Gesture.Refuse)
                    toward = who.FocusPoint + Vector3.forward;
                else if (_offer.Other >= 0 && _topic is Hit or Soaked or Bottle or Truce or Friend or Nearby)
                {
                    var other = _cast[_offer.Other];
                    toward = other.FocusPoint;
                    // A returned wave after a thaw, without buying any goodwill.
                    if (_topic == Truce && _talkAge > 1 && other.Agent.CanThink && !Performing &&
                        _room.Moment == CornerMoment.None)
                        Act(other, Gesture.Wave, who.FocusPoint, _talkAge - 1);
                }
            }
            Act(who, gesture, toward, _talkAge);
        }
    }
}
