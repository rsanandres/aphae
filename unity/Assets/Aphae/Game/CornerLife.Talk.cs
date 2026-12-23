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
        bool _choosing, _typing, _followUp, _secondTurn;
        int _lookAt;
        CornerTalk.Manner _manner;
        CornerPicture _askAbout;
        byte _offerId;
        CornerTalk.Offer _offer;
        PoolTopic _topic;
        internal byte Listener => _choosing ? _room.Talk.Voice(_talker) : byte.MaxValue;
        internal byte ChoiceId => _choosing ? _offerId : (byte)0;

        void CloseTalk()
        {
            _talker = -1;
            _choosing = _typing = _followUp = false;
        }

        void Ask()
        {
            _secondTurn = false;
            _talker = _pressed;
            OfferQuestions();
        }

        void OfferQuestions()
        {
            _followUp = false;
            _anchor = HitCentre(_talker);
            _askAbout = _pictures.Front;
            _offer = _room.Talk.Ask(_talker, _askAbout?.Includes(_talker) == true &&
                _cast[_talker].Agent.UsingObject?.Type != OfficeObject.ConfessionBooth);
            _caption = _offer.Caption;
            _offerId = (byte)(_offerId % 255 + 1);
            _choosing = true;
            _talkAge = 0;
        }

        void Answer(bool second)
        {
            int hour = DateTime.Now.Hour;
            (_topic, _caption) = _room.Talk.Answer(_offer, second, hour < 7 || hour >= 22, Performing,
                second && _offer.Second == Picture && Uneasy(_askAbout, _talker));
            Speech.Start(_room.Talk.Voice(_talker), _caption);
            _lookAt = _offer.Other;
            _manner = CornerTalk.Manner.Usual;
            _choosing = false;
            _talkAge = 0;
        }

        void SendQuestion(CornerTalk.Question question)
        {
            int hour = DateTime.Now.Hour;
            (_topic, _caption, _manner, _lookAt) = _room.Talk.Typed(_talker, question, hour < 7 || hour >= 22, Performing);
            // Keep support replies quiet, regardless of the speaker or wording.
            if (question is CornerTalk.Question.Dark or CornerTalk.Question.NeedHelp or CornerTalk.Question.Low) Speech.Stop();
            else Speech.Start(_room.Talk.Voice(_talker), _caption);
            _typing = false;
            _talkAge = 0;
            _followUp = !_secondTurn && _manner is CornerTalk.Manner.Usual or CornerTalk.Manner.Tilt &&
                question != CornerTalk.Question.Bye;
        }

        void DirectTalk(float delta)
        {
            if (_talker < 0 || _typing) return;
            _talkAge += delta;
            if (_followUp && _talkAge >= 4)
            {
                _secondTurn = true;
                OfferQuestions();
            }
            bool still = !_choosing && _manner == CornerTalk.Manner.Still;
            if (_talkAge >= (_choosing ? 5 : still ? 9 : CornerTalk.ReplySeconds)) { CloseTalk(); return; }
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
                    ShyPicture or Wary or Left or Busy or Cross or Poked => Gesture.Refuse,
                    Picture or Hit or Truce or Friend or Fine => Gesture.Wave,
                    Habit when who.Agent.Id == "emma" => Gesture.Reach,
                    Habit when who.Agent.Id is "clara" or "bob" => Gesture.Bounce,
                    Habit => Gesture.Wave,
                    _ => Gesture.Reach
                };
                if (_manner == CornerTalk.Manner.Tilt) gesture = Gesture.Tilt;
                if (_manner == CornerTalk.Manner.Still) gesture = Gesture.Still;
                if (_manner == CornerTalk.Manner.Turn) gesture = Gesture.Refuse;
                if (!still && (_talkAge > 4.7f || gesture == Gesture.Refuse))
                    toward = who.FocusPoint + Vector3.forward;
                else if (_lookAt >= 0 && _topic is Hit or Soaked or Bottle or Truce or Friend or Nearby)
                {
                    var other = _cast[_lookAt];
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
