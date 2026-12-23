#pragma once
#include <windows.h>
#include "../Mood.h"
#include <algorithm>
#include <map>
#include <set>
#include <sstream>
#include <string>
#include <vector>

namespace questions {
using namespace std;
using Words = vector<string>;
#include "vocabulary.inc"
const Words cast = {"boo","dot","pip","mona","peel"};

inline Words split(const string &s, char sep=' ') {
    istringstream input(s);
    Words result;
    for (string word; getline(input,word,sep);) if (!word.empty()) result.push_back(word);
    return result;
}

inline string join(const Words &words) {
    string s;
    for (auto &w : words) s += (s.empty() ? "" : " ") + w;
    return s;
}

inline bool matches(const string &s, const string &forms) {
    return ("|"+forms+"|").find("|"+s+"|") != string::npos;
}

inline bool distress(const Words &words, bool unmatched) {
    string line = " "+join(words)+" ";
    auto contains = [&](const Words &phrases) {
        for (auto &p : phrases) if (line.find(" "+p+" ") != string::npos) return true;
        return false;
    };
    for (auto &w : words) if (w.find("suicid")==0) return true;
    if (contains({"kill myself","hurt myself","harm myself","cut myself","cutting myself","ending it","hates me","no point"})) return true;
    if (contains({"hot","heat","heatwave","init","laughing","laughter","die of","die if","kill me if you",
                  "dying of","kms if you","kill for","cutting onions","cant go on this ride","my plant died"})) return false;
    if (unmatched) return contains({"die","died","kill","living","alive","exist","cutting","dead","dying","pills","killing","unalive"});
    return contains(signals) || contains({"kms","kill me","kill myself","wanna die","want to die","gonna die",
                                          "going to die","feel like dying","wish i could die"});
}

// Only correct an unknown word, and only if the resulting topic is unique.
inline bool nearWord(string a, string b) {
    static const auto known = [] {
        set<string> s(cast.begin(),cast.end());
        s.insert({"live","love","hate","life","die","kill","dead","fight","water","late","worry","hell"});
        for (auto list : {&english,&filipino,&named})
            for (auto &forms : *list) for (auto &form : split(forms,'|'))
                for (auto &word : split(form)) s.insert(word);
        return s;
    }();
    if (a.size()<3 || b.size()<4 || known.count(a)) return false;
    if (a.size()<b.size()) swap(a,b);
    if (a.size()>b.size()+1) return false;
    size_t i=0;
    while (i<b.size() && a[i]==b[i]) ++i;
    if (a.size()!=b.size()) return a.substr(i+1)==b.substr(i);
    if (i==a.size()) return false;
    if (a.substr(i+1)==b.substr(i+1)) return true;
    if (i+1<a.size()) swap(a[i],a[i+1]);
    return a==b;
}

inline bool nearClause(const Words &words, const string &forms) {
    for (auto &form : split(forms,'|')) {
        auto pattern = split(form);
        if (pattern.size()!=words.size()) continue;
        int edits=0;
        for (size_t i=0; i<words.size(); ++i) {
            if (words[i]==pattern[i]) continue;
            if (++edits>1 || !nearWord(words[i],pattern[i])) { edits=2; break; }
        }
        if (edits==1) return true;
    }
    return false;
}

inline int clause(Words words, bool fuzzy) {
    string s=join(words);
    for (auto &w : words)
        if (matches(w,"dont|didnt|not|no|never|cant|arent|isnt|wasnt|wont|wouldnt|stop|hindi|wag|huwag")) return 0;
    if (matches(s,"shut up|you suck|youre stupid|you are stupid|idiot|i hate you|fuck you|go away|youre ugly|tanga ka")) return 12;
    if (matches(s,"did you splash me|you splashed me|did you get me wet")) return 34;
    if (matches(s,"who splashed|who splashed you")) return 35;
    if (s=="who got you wet") return 38;
    if (matches(s,"i have a secret|ive got a secret|i have secrets|i know a secret|can i tell you a secret|may sikreto ako")) return 36;
    if (matches(s,"tulong|tulungan mo ako|help me|i need help|can you help me")) return 37;
    if (matches(s,"spill the tea|what are you hiding|tell me something private|what are you keeping from me")) return 11;
    for (auto &w : words) if (matches(w,"secret|secrets|sekreto|sikreto|lihim|confession|gossip")) return 11;
    for (int i=1; i<11; ++i) if (matches(s,english[i]) || matches(s,filipino[i])) return i;
    int person=-1;
    for (auto &w : words) {
        auto it=find(cast.begin(),cast.end(),w);
        if (it==cast.end()) continue;
        if (person>=0) return 0;
        person=int(it-cast.begin());
        w="#";
    }
    if (person>=0) for (int i=0; i<4; ++i) if (matches(join(words),named[i])) return 14+5*i+person;
    if (!fuzzy) return 0;
    int answer=0;
    for (int i=person<0 ? 1 : 0; i<(person<0 ? 11 : 4); ++i) {
        if (person<0 ? nearClause(words,english[i]) || nearClause(words,filipino[i]) : nearClause(words,named[i])) {
            if (answer) return 0;
            answer=person<0 ? i : 14+5*i+person;
        }
    }
    return answer;
}

// All the vocabulary is ASCII. Keep each other letter as one unmatched
// UTF-16 unit for the one-edit comparison, never as a word boundary.
inline string normalize(const string &utf8) {
    int n=MultiByteToWideChar(CP_UTF8,0,utf8.data(),int(utf8.size()),nullptr,0);
    if (!n) return {};
    wstring text(n,L'\0');
    MultiByteToWideChar(CP_UTF8,0,utf8.data(),int(utf8.size()),text.data(),n);
    CharLowerBuffW(text.data(),n);
    vector<WORD> types(n),marks(n);
    GetStringTypeW(CT_CTYPE1,text.data(),n,types.data());
    GetStringTypeW(CT_CTYPE3,text.data(),n,marks.data());
    string line;
    for (int i=0;i<n;++i) {
        wchar_t c=text[i];
        if (c==L'\'' || c==L'’') continue;
        if ((types[i] & (C1_ALPHA|C1_DIGIT)) || (marks[i] & (C3_NONSPACING|C3_VOWELMARK)))
            line+=c<128 ? char(c) : '?';
        else line+=' ';
    }
    return line;
}

inline int understand(const string &line, unsigned listener) {
    static const map<string,string> shortcuts = {{"u","you"},{"r","are"},{"ya","you"},{"yuo","you"},
        {"ur","your"},{"doin","doing"},{"splsh","splash"},{"splah","splash"},{"happend","happened"},
        {"rn","now"},{"pls","please"}};
    Words words;
    for (auto &word : split(normalize(line))) {
        if (word=="self" && !words.empty() && words.back()=="my") words.back()="myself";
        else words.push_back(shortcuts.count(word) ? shortcuts.at(word) : word);
    }
    // Normalize just the idiom so "laughing" cannot mask a separate signal.
    for (size_t i=1; i<words.size(); ++i) {
        if (words[i]!="laughing") continue;
        if (words[i-1]=="crying") words[i]="laughs";
        if (i>=2 && words[i-2]=="killing" && words[i-1]=="myself") {
            words[i]="laughs";
            words.erase(words.begin()+i-2,words.begin()+i);
            i-=2;
        }
    }
    if (distress(words,false) || distressVariant(join(words).c_str())) return 13;
    auto original=words;
    string name=listener<cast.size() ? cast[listener] : "";
    while (words.size()>1 && (words.back()==name || matches(words.back(),"today|lol|na|ha|ba|please|po|tho"))) words.pop_back();
    if (words.size()>1 && words.front()==name) words.erase(words.begin());
    if (int exact=clause(words,false)) return exact;
    while (words.size()>1 && (words.front()==name || words.front()=="hey")) words.erase(words.begin());
    if (words.size()>2 && words.back()=="that" && words[words.size()-2]=="for") words.resize(words.size()-2);
    words.erase(remove_if(words.begin(),words.end(),[](auto &w){return matches(w,"so|just|now|there|still|tho");}),words.end());
    if (int topic=clause(words,true)) return topic;
    if (matches(join(original),"dead tired|im dead tired|i am dead tired|im dead lol|i am dead lol")) return 0;
    if (distress(original,true)) return 13;
    if (words.empty()) return 0;
    if (original.front()==name && !matches(words.front(),"i|im|ive")) return 0;
    return lowMood(join(words).c_str(),line.find('?')!=string::npos) ? 39 : 0;
}
}
