using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace StarlightCabaret
{
    internal sealed partial class QuestRooms
    {
        static bool ReadsGlass(View view, Vector3 body) =>
            Mathf.Sign(body.x-view.Centre.x)==Mathf.Sign(view.BoardAt.x-view.Centre.x);

        static bool OnGallery(View view, Vector3 body) =>
            body.y>2.2f && body.z<view.Centre.z-(float)view.Def["size"][2]*.5f+2.3f;

        static string CountOf(int n, JToken total) => total==null ? n.ToString() : n+"/"+(int)total;

        // Keep the role and the next action in the mission line. Sequences, recipes,
        // signs, the shelf catalogue and blueprint values stay on their own surfaces.
        static string Direction(View v, JObject s, JObject run, Vector3 body)
        {
            int I(string key) => (int?)s[key]??0;
            int N(string key) => (s[key] as JArray)?.Count??0;
            bool easy=(string)run["level"]=="easy", solo=(bool?)s["solo"]==true;
            string tally=I("entered")+"/"+N("code");
            switch(v.Type)
            {
                case "wardrobe":
                    if(!(s["photo"] is JObject photo))return L.T("Сверьте костюмы и лицо с доской");
                    if((bool)photo["placed"])return I("held")>0 ? L.T("Замрите · ")+I("held")+"/"+I("hold")+L.T(" с") :
                        L.T("Повторите костюмы и лицо · держите ")+I("hold")+L.T(" с");
                    if((bool)photo["found"])return L.T("Отнесите половинку к раме");
                    if(v.Tailor!=null)return Tailor.Goal(photo,run,false);
                    return L.T("Ищите снимок · осмотрено ")+photo["searched"].Count(x=>(int)x==1)+"/"+photo["searched"].Count();
                case "sequence":
                    if(solo && I("entered")<N("code"))return L.T("Нажмите ")+Call(s,(int)s["code"][I("entered")])+" · "+tally;
                    bool reader=ReadsGlass(v,body);
                    return (Coded(s)?reader?L.T("Диктуйте по три позывных"):L.T("Кнопки меняются через три сигнала"):
                        reader?L.T("Диктуйте цифры"):L.T("Нажимайте по диктовке"))+" · "+tally;
                case "deliver":
                    if(I("carriers")<2)return L.T("Донесите сундук до постамента и отпустите");
                    return L.T("Держат ")+I("hands")+"/"+I("carriers")+(I("hands")<I("carriers")?L.T(" · беритесь вместе"):L.T(" · отпустите на постаменте"));
                case "reach":
                    float gap=Vector3.Distance(body+Vector3.up*.9f,v.Points[0])-PressReach;
                    return gap<=0 ? L.T("Кнопка в пределах досягаемости") :
                        L.T("Сложите ступени · до зоны нажатия ")+gap.ToString("0.0")+L.T(" м");
                case "boiler":
                    var band=s["band"]??v.Def["puzzle"]["band"];
                    int ready=s["pressure"].Count(p=>(float)p>=(float)band[0]&&(float)p<=(float)band[1]);
                    if((bool?)s["paired"]==true)
                        return L.T("Два вентиля на каждого · ")+ready+"/"+N("pressure")+" · "+I("steady")+"/"+I("hold")+L.T(" с");
                    return L.T("В норме ")+ready+"/"+N("pressure")+" · "+(int)band[0]+"–"+(int)band[1]+" · "+I("steady")+"/"+I("hold")+L.T(" с");
                case "floor":
                    if(v.Floor?.AwaitingRole==true)return L.T("Смена ролей · новый путь");
                    if(v.Floor?.Blackout==true)return L.T("Лампа погасла · путь не изменился");
                    if(solo)return L.T("Идите по подсвеченным доскам");
                    return L.T("Переход ")+(I("half")+1)+" · "+(OnGallery(v,body)?L.T("ведите по карте"):L.T("слушайте галерею"))+L.T(" · дошли ")+CountOf(I("arrived"),s["walkers"]);
                case "memory":
                    if(s["glimpse"] is JArray)return L.T("Две пары подряд · запомните синий ящик");
                    int up=s["drawers"].Count(x=>(int)x>=0)-I("matched");
                    return L.T("Пары ")+I("matched")/2+"/"+I("pairs")+" · "+(up==1?L.T("найдите второй ящик"):up==2?L.T("запомните разные буквы"):L.T("откройте ящик"));
                case "mirrors":
                    if(s["axis"] is JArray && I("lit")<v.Points.Length)return L.T("Совместите стрелки с метками · вращаются два соседних зеркала");
                    if(I("lit")==v.Points.Length && s["occupied"] is JArray plates)
                        return L.T("Займите плиты · ")+plates.Count(p=>(bool)p)+"/"+I("plates_needed")+(I("hold_pct")>0?" · "+I("hold_pct")+"%":"");
                    return I("lit")<v.Points.Length ? L.T("Луч ")+I("lit")+"/"+v.Points.Length+L.T(" · поворот меняет и соседа") :
                        I("plates_needed")==1 ? L.T("Луч дошёл · встаньте на одну плиту") : L.T("Луч дошёл · займите плиты вместе");
                case "gather":return L.T("За мостом ")+CountOf(I("inside"),s["total"])+L.T(" · ждите всех за краем провала");
                case "pipes":return (bool?)s["flowing"]==true ? L.T("Вода пошла · не трогайте трубы") :
                    L.T("Соедините вход с выходом справа · мокрых секций ")+s["wet"].Count(x=>(int)x==1);
                case "order":return L.T("Рецепт ")+I("done")+"/"+N("recipe")+L.T(" · по одному на стол и отпустить");
                case "sort":return (solo?L.T("Сверьте книги с подписями столиков"):OnGallery(v,body)?L.T("Диктуйте номера и цвета"):L.T("Книги на столики по диктовке"))+" · "+I("placed")+"/"+I("total");
                case "toss":
                    var by=s["by"] as JArray;
                    int count=I("throwers");
                    bool wait=count>1 && by!=null && by.Skip(Hard(run)?by.Count/count*count:Mathf.Max(0,by.Count-1)).Any(a=>(int)a==CabaretNetwork.Actor);
                    return L.T("Попадания ")+I("hit")+"/"+N("order")+" · "+(wait?L.T("передайте ход"):L.T("бросайте из-за черты"));
                case "relay":
                    string job=(bool?)s["accepted"]==true ? L.T("Зачтено · ждите") : solo?L.T("Нажмите знак · ")+SignNames[I("show")%SignNames.Length] : ReadsGlass(v,body)?L.T("Назовите знак"):L.T("Нажмите названную рамку");
                    ulong tick=NativeCabaretClient.FestiveTick, until=(ulong?)s["until"]??0;
                    return job+" · "+I("streak")+"/"+I("length")+(tick>0&&until>tick?" · "+Mathf.CeilToInt((until-tick)/NativeCabaretClient.TickHz)+L.T(" с"):"");
                case "cellar":return L.T("Знаки ")+tally+L.T(" · несите фонарь к меткам");
                case "simon":
                    return L.T("Круг ")+Mathf.Min(I("round")+1,I("rounds"))+"/"+I("rounds")+" · "+
                        ((bool)s["listening"]?L.T("ваш ответ ")+I("entered")+"/"+(I("first")+I("round")):Hard(run)?L.T("слушайте без огней"):L.T("слушайте мелодию"));
                case "voyage":
                    if((bool?)s["departed"]!=true)return L.T("Смотрите на знаки над путями");
                    if(run["hint"]?.Type==JTokenType.String && CanEnterSign(s))
                        return L.T("Замок ")+tally+L.T(" · наведите на знак в вагоне и нажмите ")+CabaretPlugin.UseName;
                    return L.T("Замок ")+tally+" · "+(I("passed")>I("entered")?(Hard(run)?L.T("введите до следующего знака"):L.T("введите пройденный знак")):L.T("дождитесь проезда под знаком"));
                case "mailrush":
                    return L.T("Отправлено ")+I("delivered")+"/"+I("total")+" · "+(I("pad")>=0?L.T("сверьте штамп с часами"):N("orders")>0?L.T("проверьте распоряжения"):L.T("читайте бирки под лампой"));
                case "scales":
                    float held=(float?)s["held"]??0;
                    string action=held>0?L.T("замрите ")+held.ToString("0.0")+"/"+I("hold")+L.T(" с"):
                        I("reader")==CabaretNetwork.Actor?L.T("направляйте с галереи"):
                        I("kind")==1?L.T("поднимите корзину"):I("kind")==2?L.T("уравновесьте лёд"):L.T("уравновесьте груз");
                    return L.T("Этап ")+Mathf.Min(I("stage")+1,I("stages"))+"/"+I("stages")+" · "+action;
                case "safe":
                    return L.T("Модули ")+I("opened")+"/"+I("total")+" · "+(v.Safe.InVault(body)?L.T("опишите сейф архиву"):L.T("прочитайте правило вслух"));
                case "snowman":
                    if(I("held")>0)return L.T("Не трогайте снеговика · ")+I("held")+L.T("/2 с");
                    if(!easy && (bool?)s["secret"]==true && v.Snowman.OnGallery(body))return L.T("Диктуйте размеры и наряд с чертежа");
                    if(N("man")==0 && NativeProps.InHand<0 && !v.Snowman.OnGallery(body))
                        return L.T("Посмотрите на снег · ")+CabaretPlugin.UseName+L.T(" — слепить снежок");
                    if(N("man")<3)return L.T("Шары ")+N("man")+L.T("/3 · катайте и складывайте в кольце");
                    int dressed=s["wants"].Count(w=>s["worn"].Any(x=>(int)x==(int)w));
                    return L.T("Наряд ")+dressed+"/"+N("wants")+" · "+(dressed<N("wants")?L.T("сверьте с чертежом"):L.T("проверьте размеры и поворот"));
                case "curling":
                    string turn=s["up_side"]?.Type==JTokenType.Integer?(I("up_side")==0?L.T("красные"):L.T("синие")):L.T("подсчёт");
                    return L.T("Энд ")+Mathf.Min(I("end")+1,I("ends"))+"/"+I("ends")+" · "+turn+" · "+
                        ((bool?)s["swept"]==true?L.T("натираете лёд"):L.T("камень ")+Mathf.Min(I("next")+1,N("order"))+"/"+N("order"));
                default:return v.Title;
            }
        }

        static string Hint(View v, JObject run)
        {
            var hint=(string)run["hint"];
            if(string.IsNullOrEmpty(hint))return "";
            hint=L.Id("room."+(string)run["id"]+".hint",hint);
            var s=run["state"];
            if((bool?)s["solo"]==true)return L.T("Подсказка напарника теперь видна вам.");
            switch(v.Type)
            {
                case "sequence":
                    if(s is JObject signal&&Coded(signal))return Hard(run)?L.T("Передавайте тройки. После трёх сигналов кнопки меняются. Ошибка сбрасывает всё."):
                        L.T("Передавайте тройки. Кнопки меняются после каждой тройки. Готовые тройки сохраняются.");
                    break;
                case "wardrobe":
                    if(s["photo"] is JObject photo)
                    {
                        if((bool)photo["placed"])return L.T("Esc → Skins. Каждому свой костюм. Повторите лицо вместе.");
                        if(v.Tailor!=null && !(bool)photo["found"])return Tailor.Hint(photo,run,v);
                        return (bool)photo["found"]?L.T("Поднесите снимок к раме под доской."):L.T("Осмотрите тайники в комнате. Найдите вторую половину снимка.");
                    }
                    break;
                case "floor":return (int?)s["lamp"]>=0?L.T("Галерея видит часть пути. Запоминайте ряды, пока горит свет."):
                    L.T("Сверяйте каждый шаг с галереей. После падения маршрут меняется.");
                case "boiler":
                    if((bool?)s["paired"]==true)return L.T("У каждого два вентиля. Когда появятся стрелки, сбросьте пар один раз и идите к своему второму вентилю.")+
                        ((float?)s["coupled"]>0?L.T(" Часть пара уходит в соседний котёл."):"");
                    return (float?)s["coupled"]>0?L.T("При сбросе часть пара уходит в соседний котёл. Договоритесь об очереди."):
                    L.T("Давление растёт само. Стравливайте понемногу, когда стрелка вверху.");
                case "memory":return L.T("Найдите две пары подряд, и синий ящик ненадолго покажет букву.");
                case "toss":return (int?)s["throwers"]>1 && Hard(run)?L.T("Бросайте из-за черты. Прежде чем повторить, дайте попасть каждому."):
                    L.T("Сверьте номер бочки. Бросайте из-за черты. Снежок вернётся сам.");
                case "mailrush":
                    if((int?)s["pad"]>=0)return L.T("Сверьте час на штампе с вокзальными часами. Затем поставьте штамп.");
                    if(s["orders"] is JArray orders && orders.Count>0)return L.T("Сначала сверьтесь с распоряжениями у стола. Хрупкое не бросайте.");
                    return L.T("Читайте бирки под лампой. Районы — на галерею, транзит и мешки — в вагон.");
                case "relay":return L.T("Назовите знак за стеклом. Другая сторона нажимает рамку. Нужно подряд: ")+s["length"]+".";
                case "mirrors":return L.T("Поворот меняет и следующее зеркало. Когда луч дойдёт до конца, ")+((int?)s["plates_needed"]==1?L.T("встаньте на одну плиту."):L.T("займите плиты вместе."));
                case "deliver":if((int?)s["carriers"]==1)return L.T("Перенесите сундук через барьеры и отпустите на постаменте.");break;
                case "order":if((string)run["level"]=="easy")return L.T("Кладите по одному продукту по рецепту. При ошибке вернётся только лишний продукт.");break;
                case "scales":return (bool?)s["open"]==true?L.T("Робот весит 60 кг. Смотрите на нижнюю стрелку и меняйте груз на чашах."):
                    L.T("Робот весит 60 кг. Читающий на галерее командует «легче», «тяжелее», «замри».");
                case "simon":return (bool?)s["by_ear"]==true?L.T("Слушайте высоту нот. После паузы повторите мелодию каждый на своих колоколах."):
                    L.T("Назовите номера по порядку. Дождитесь паузы перед ответом.");
                case "snowman":
                    if((s["man"] as JArray)?.Count==3)return L.T("Сверьте наряд и направление с чертежом. Отойдите от снеговика.");
                    return L.T("Посмотрите под ноги и нажмите ")+CabaretPlugin.UseName+L.T(". Катайте шар до нужного размера.");
            }
            return hint;
        }
    }
}
