#pragma once
#include <stdbool.h>
#include <string.h>

// Both hosts pass lowercase words separated by single spaces. Consume the
// first matching alternative at a word boundary, longest alternatives first.
static const char *moodAfter(const char *s, const char *forms) {
    while (*forms) {
        size_t n = strcspn(forms, "|");
        if (!strncmp(s, forms, n) && (!s[n] || s[n] == ' '))
            return s + n + (s[n] == ' ');
        forms += n;
        if (*forms) ++forms;
    }
    return NULL;
}

// Additional signals only. Keep the existing explicit and fallback checks.
// Constrain spelling variants to their context: "liv" alone isn't a signal.
static bool distressVariant(const char *s) {
    while (*s) {
        if (moodAfter(s, "k m s|km s|k ms|end it al|end it all|ending it all|end my lyfe|selfharm|self hrm|"
                         "gusto ko mamatay|gusto kong mamatay|gusto ko na mamatay|gusto ko nang mamatay|"
                         "magpapakamatay|magpakamatay|magpapakamatayako|magpapakamaty|papakamatay|"
                         "suicdal|suicdial|sucidal|sucide|suisidal|suiside|suicial|suicde|suicadl|suicidle|siucidal|sucicidal")) return true;
        const char *p = moodAfter(s, "kill|kil|kll|kiil|k1ll|killl|klil|killing|kiling|hurt|hurting|hert|hrt|"
                                     "harm|harming|hrm|cut|cutting|cuting");
        if (p && moodAfter(p, "myself|myslef|mysefl|mysef|my self|my selfe|msyelf|myslf|my slf|meself|mysel|myeslf|myselef")) return true;

        p = moodAfter(s, "i am feeling|im feeling|im|i am|i feel");
        if (p && moodAfter(p, "depresed|deppressed|depressd|worthles|wortheless|hopless|hopeles")) return true;
        if (moodAfter(s, "i h8 myself|i hate myslef|i h8 my life|i wish i was ded|i wish i were ded|"
                         "i want to disapear|i wanna disappear|i wanna end it|i cant go on anymore|"
                         "noone likes me|noone loves me|no one loves me")) return true;
        p = moodAfter(s, "no one cares");
        if (p) {
            const char *about = moodAfter(p, "about");
            if (!about || !*about || moodAfter(about, "me|us|you|him|her|them|anyone|my life|my feelings|how i")) return true;
        }
        p = moodAfter(s, "want to|want 2|wnt to|wanna|wana|wna|wnna|wan na|wish i could");
        if (p && (moodAfter(p, "dei|diie|d1e|diee|end my life|end it all") || !strcmp(p, "dye"))) return true;
        p = moodAfter(s, "dont|don t|dnt|dontt|dn t|dun|do not");
        if (p) {
            p = moodAfter(p, "want to|want 2|wnt to|wanna|wana|wna|wnna");
            if (p && moodAfter(p, "live|liv|lve|livee|be here")) return true;
            const char *wake = p ? moodAfter(p, "wake up") : NULL;
            if (wake && !moodAfter(wake, "early|this early|for work|for school")) return true;
        }
        p = moodAfter(s, "ayoko|ayaw ko|ayawko|ayokong|ayko");
        if (!p) p = moodAfter(s, "pagod na ako|pagod na ko|pagod nako|pagod na akong|pagod na kong|pagod n ako|pagod na aq");
        if (p) {
            const char *rest = moodAfter(p, "na pong|nang|na|n");
            if (moodAfter(rest ? rest : p, "mabuhay|mabuhy|mabuhai|mabuh ay|mabuhayy|mabuhya")) return true;
        }
        s += strcspn(s, " ");
        if (*s) ++s;
    }
    return false;
}

static const char *moodStrength(const char *s) {
    const char *next;
    while ((next = moodAfter(s, "really|so|soo|sooo|soooo|a little|a bit|pretty|kinda|very|just|still")))
        s = next;
    return s;
}

static bool moodTime(const char *s) {
    if (!*s) return true;
    const char *rest = moodAfter(s, "right now|right|now|today|lately|tonight|again|anymore|af");
    return rest && !*rest;
}

static bool moodEnding(const char *s) {
    return s && (moodTime(s) || moodAfter(s, "about|because|cause|cuz|since|and"));
}

static bool lowMood(const char *s, bool question) {
    const char *p;
    while ((p = moodAfter(s, "hi|hey|idk|honestly"))) s = p;
    // A fragment with a question mark is usually about the listener.
    if (question && !moodAfter(s, "i|im|ive|iam|my day|imsad|imlonely")) return false;

    p = moodAfter(s, "malungkot ako talaga|malungkot po ako|malungkot ako ngayon|malungkot ako sobra|"
                     "malungkot ako|malungkot aq|malungkot|sobrang malungkot ako|nalulungkot ako|nalulungkot|"
                     "ang lungkot lungkot ko|ang lungkot ko ngayon|ang lungkot ko|ang lungkot naman|ang lungkot|"
                     "lungkot ko|lungkot|sobrang lungkot ko|sobrang lungkot|sad ako|lonely ako|"
                     "pagod na ako sa lahat|pagod na ko sa lahat|pagod na ako|pagod na q|pagod n ako|pagod na akoh|"
                     "pagod na ko|pagod nako|pagod na pagod na ako|pagod na aq");
    if (p) return moodTime(p);
    p = moodAfter(s, "di na ako|hindi na ako|di ako|hindi ako");
    if (p) return moodEnding(moodAfter(p, "okay|ok|ayos"));

    if (moodEnding(moodAfter(s, "imsad|imlonely|i wanna cry|i want to cry|today sucked"))) return true;
    p = moodAfter(s, "today was|my day was");
    if (p) return moodEnding(moodAfter(moodStrength(p), "bad|awful|rough|hard|terrible|a bad day"));

    p = moodAfter(s, "i had a|had a|ive had a|im having a|i am having a|having a|what a");
    const char *day = moodAfter(moodStrength(p ? p : s), "bad day|rough day|hard day|terrible day|awful day|sad day");
    if (day) return moodEnding(day) || moodAfter(day, "at work|at school|at home|at uni|at college");

    // Anchor the subject. Do not scan past a negation or another person.
    p = moodAfter(s, "ive been|i have been|im|i am|i m|iam|i");
    s = moodStrength(p ? p : s);
    p = moodAfter(s, "crying");
    if (p) {
        if (moodTime(p)) return true;
        // Crying can also be laughter. Only accept a reason that expresses sadness.
        p = moodAfter(p, "because im|because i am|because i feel");
        return p && moodEnding(moodAfter(moodStrength(p), "sad|lonely|down|low"));
    }
    if (moodEnding(moodAfter(s, "not ok|not okay|not fine|not alright|not all right|not doing well|not doing great|"
                               "not feeling okay|not feeling ok|not feeling good|dont feel ok|dont feel okay|"
                               "not okk|notok|not okey|not okayy|tired of everything|tired of evrything|"
                               "tired of it all|sick of everything|all alone|miserable"))) return true;
    p = moodAfter(s, "feeling|feelin|feel");
    if (p) {
        s = moodStrength(p);
        if (moodEnding(moodAfter(s, "low|down|dwn|donw|blue|awful|terrible|like crying|miserable"))) return true;
    }
    // Unrestricted fuzzy matching would also change "lovely" to "lonely".
    return moodEnding(moodAfter(s, "sad|sadd|saddd|sda|saadd|saad|s ad|lonely|lonly|lonley|lonlely|lonelyy"));
}
