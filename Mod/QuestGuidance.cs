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
            bool easy=(string)run["level"]=="easy";
            string tally=I("entered")+"/"+N("code");
            switch(v.Type)
            {
                case "wardrobe":
                    if(!(s["photo"] is JObject photo))return "Сверьте костюмы и лицо с доской";
                    if((bool)photo["placed"])return I("held")>0 ? "Замрите · "+I("held")+"/"+I("hold")+" с" :
                        "Повторите костюмы и лицо · держите "+I("hold")+" с";
                    if((bool)photo["found"])return "Отнесите половинку к раме";
                    return "Ищите снимок · осмотрено "+photo["searched"].Count(x=>(int)x==1)+"/"+photo["searched"].Count();
                case "sequence":return (ReadsGlass(v,body)?"Диктуйте цифры":"Нажимайте по диктовке")+" · "+tally;
                case "deliver":
                    if(I("carriers")<2)return "Донесите сундук до постамента и отпустите";
                    return "Держат "+I("hands")+"/"+I("carriers")+(I("hands")<I("carriers")?" · беритесь вместе":" · отпустите на постаменте");
                case "reach":
                    float gap=Vector3.Distance(body+Vector3.up*.9f,v.Points[0])-PressReach;
                    return gap<=0 ? "Кнопка в пределах досягаемости" :
                        "Сложите ступени · до зоны нажатия "+gap.ToString("0.0")+" м";
                case "boiler":
                    var band=s["band"]??v.Def["puzzle"]["band"];
                    int ready=s["pressure"].Count(p=>(float)p>=(float)band[0]&&(float)p<=(float)band[1]);
                    return "В норме "+ready+"/"+N("pressure")+" · "+(int)band[0]+"–"+(int)band[1]+" · "+I("steady")+"/"+I("hold")+" с";
                case "floor":
                    return "Переход "+(I("half")+1)+" · "+(OnGallery(v,body)?"ведите по карте":"слушайте галерею")+" · дошли "+CountOf(I("arrived"),s["walkers"]);
                case "memory":
                    int up=s["drawers"].Count(x=>(int)x>=0)-I("matched");
                    return "Пары "+I("matched")/2+"/"+I("pairs")+" · "+(up==1?"найдите второй ящик":up==2?"запомните разные буквы":"откройте ящик");
                case "mirrors":
                    return I("lit")<v.Points.Length ? "Луч "+I("lit")+"/"+v.Points.Length+" · поворот меняет и соседа" :
                        I("plates_needed")==1 ? "Луч дошёл · встаньте на одну плиту" : "Луч дошёл · займите плиты вместе";
                case "gather":return "За мостом "+CountOf(I("inside"),s["total"])+" · ждите всех за краем провала";
                case "pipes":return (bool?)s["flowing"]==true ? "Вода пошла · не трогайте трубы" :
                    "Соедините вход с выходом справа · мокрых секций "+s["wet"].Count(x=>(int)x==1);
                case "order":return "Рецепт "+I("done")+"/"+N("recipe")+" · по одному на стол и отпустить";
                case "sort":return (OnGallery(v,body)?"Диктуйте номера и цвета":"Книги на столики по диктовке")+" · "+I("placed")+"/"+I("total");
                case "toss":
                    var by=s["by"] as JArray;
                    int count=I("throwers");
                    bool wait=count>1 && by!=null && by.Skip(Hard(run)?by.Count/count*count:Mathf.Max(0,by.Count-1)).Any(a=>(int)a==CabaretNetwork.Actor);
                    return "Попадания "+I("hit")+"/"+N("order")+" · "+(wait?"передайте ход":"бросайте из-за черты");
                case "relay":
                    string job=(bool?)s["accepted"]==true ? "Зачтено · ждите" : ReadsGlass(v,body)?"Назовите знак":"Нажмите названную рамку";
                    ulong tick=NativeCabaretClient.FestiveTick, until=(ulong?)s["until"]??0;
                    return job+" · "+I("streak")+"/"+I("length")+(tick>0&&until>tick?" · "+Mathf.CeilToInt((until-tick)/NativeCabaretClient.TickHz)+" с":"");
                case "cellar":return "Знаки "+tally+" · несите фонарь к меткам";
                case "simon":
                    return "Круг "+Mathf.Min(I("round")+1,I("rounds"))+"/"+I("rounds")+" · "+
                        ((bool)s["listening"]?"ваш ответ "+I("entered")+"/"+(I("first")+I("round")):Hard(run)?"слушайте без огней":"слушайте мелодию");
                case "voyage":
                    if((bool?)s["departed"]!=true)return "Смотрите на знаки над путями";
                    if(run["hint"]?.Type==JTokenType.String && CanEnterSign(s))
                        return "Замок "+tally+" · наведите на знак в вагоне и нажмите "+CabaretPlugin.UseKey;
                    return "Замок "+tally+" · "+(I("passed")>I("entered")?(Hard(run)?"введите до следующего знака":"введите пройденный знак"):"дождитесь проезда под знаком");
                case "mailrush":
                    return "Отправлено "+I("delivered")+"/"+I("total")+" · "+(I("pad")>=0?"сверьте штамп с часами":N("orders")>0?"проверьте распоряжения":"читайте бирки под лампой");
                case "scales":
                    float held=(float?)s["held"]??0;
                    string action=held>0?"замрите "+held.ToString("0.0")+"/"+I("hold")+" с":
                        I("reader")==CabaretNetwork.Actor?"направляйте с галереи":
                        I("kind")==1?"поднимите корзину":I("kind")==2?"уравновесьте лёд":"уравновесьте груз";
                    return "Этап "+Mathf.Min(I("stage")+1,I("stages"))+"/"+I("stages")+" · "+action;
                case "safe":
                    return "Модули "+I("opened")+"/"+I("total")+" · "+(v.Safe.InVault(body)?"опишите сейф архиву":"прочитайте правило вслух");
                case "snowman":
                    if(I("held")>0)return "Не трогайте снеговика · "+I("held")+"/2 с";
                    if(!easy && (bool?)s["secret"]==true && v.Snowman.OnGallery(body))return "Диктуйте размеры и наряд с чертежа";
                    if(N("man")<3)return "Шары "+N("man")+"/3 · катайте и складывайте в кольце";
                    int dressed=s["wants"].Count(w=>s["worn"].Any(x=>(int)x==(int)w));
                    return "Наряд "+dressed+"/"+N("wants")+" · "+(dressed<N("wants")?"сверьте с чертежом":"проверьте размеры и поворот");
                case "curling":
                    string turn=s["up_side"]?.Type==JTokenType.Integer?(I("up_side")==0?"красные":"синие"):"подсчёт";
                    return "Энд "+Mathf.Min(I("end")+1,I("ends"))+"/"+I("ends")+" · "+turn+" · "+
                        ((bool?)s["swept"]==true?"натираете лёд":"камень "+Mathf.Min(I("next")+1,N("order"))+"/"+N("order"));
                default:return v.Title;
            }
        }

        static string Hint(View v, JObject run)
        {
            var hint=(string)run["hint"];
            if(string.IsNullOrEmpty(hint))return "";
            var s=run["state"];
            switch(v.Type)
            {
                case "wardrobe":
                    if(s["photo"] is JObject photo)
                    {
                        if((bool)photo["placed"])return "Esc → Skins. Каждому свой костюм. Повторите лицо вместе.";
                        return (bool)photo["found"]?"Поднесите снимок к раме под доской.":"Осмотрите тайники в комнате. Найдите вторую половину снимка.";
                    }
                    break;
                case "floor":return (int?)s["lamp"]>=0?"Галерея видит часть пути. Запоминайте ряды, пока горит свет.":
                    "Сверяйте каждый шаг с галереей. После падения маршрут меняется.";
                case "boiler":return (float?)s["coupled"]>0?"При сбросе часть пара уходит в соседний котёл. Договоритесь об очереди.":
                    "Давление растёт само. Стравливайте понемногу, когда стрелка вверху.";
                case "memory":return "Называйте ряд и место вслух. Совпавшие пары остаются открытыми.";
                case "toss":return (int?)s["throwers"]>1 && Hard(run)?"Бросайте из-за черты. Прежде чем повторить, дайте попасть каждому.":
                    "Сверьте номер бочки. Бросайте из-за черты. Снежок вернётся сам.";
                case "mailrush":
                    if((int?)s["pad"]>=0)return "Сверьте час на штампе с вокзальными часами. Затем поставьте штамп.";
                    if(s["orders"] is JArray orders && orders.Count>0)return "Сначала сверьтесь с распоряжениями у стола. Хрупкое не бросайте.";
                    return "Читайте бирки под лампой. Районы — на галерею, транзит и мешки — в вагон.";
                case "relay":return "Назовите знак за стеклом. Другая сторона нажимает рамку. Нужно подряд: "+s["length"]+".";
                case "mirrors":return "Поворот меняет и следующее зеркало. Когда луч дойдёт до конца, "+((int?)s["plates_needed"]==1?"встаньте на одну плиту.":"займите плиты вместе.");
                case "deliver":if((int?)s["carriers"]==1)return "Перенесите сундук через барьеры и отпустите на постаменте.";break;
                case "order":if((string)run["level"]=="easy")return "Кладите по одному продукту по рецепту. При ошибке вернётся только лишний продукт.";break;
                case "scales":return (bool?)s["open"]==true?"Робот весит 60 кг. Смотрите на нижнюю стрелку и меняйте груз на чашах.":
                    "Робот весит 60 кг. Читающий на галерее командует «легче», «тяжелее», «замри».";
                case "simon":return (bool?)s["by_ear"]==true?"Слушайте высоту нот. После паузы повторите мелодию каждый на своих колоколах.":
                    "Назовите номера по порядку. Дождитесь паузы перед ответом.";
                case "snowman":
                    if((s["man"] as JArray)?.Count==3)return "Сверьте наряд и направление с чертежом. Отойдите от снеговика.";
                    return "Посмотрите под ноги и нажмите "+CabaretPlugin.UseKey+". Катайте шар до нужного размера.";
            }
            return hint;
        }
    }
}
