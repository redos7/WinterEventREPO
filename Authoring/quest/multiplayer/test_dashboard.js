const fs=require("fs"),vm=require("vm"),path=require("path");
const directory=process.argv[2];const read=file=>fs.readFileSync(path.join(directory,file),'utf8');
const js=read('index.html').split('<script>')[1].split('</script>')[0];
const items=JSON.parse(read('gallery.json'));let elements={};function el(){return {innerHTML:'',setAttribute(){},replaceChildren(...n){this.children=n}}}
let box={document:{getElementById(x){return elements[x]??=el()},createElement:el},location:{hash:''},addEventListener(){}};
vm.createContext(box);vm.runInContext(js,box);let count=0;
for(let row of items)for(let name of row.photos){
 box.location.hash='#'+row.case.replace('-','/')+'/'+name.split('-').at(-1);box.render();
 if(elements.title.textContent!==row.title||!elements.state.href.includes(name))throw Error(row.case);
 let refs=[elements.state.href,...Array.from((elements.photos.innerHTML+elements.notes.innerHTML).matchAll(/(?:src|href)="([^"]+)"/g),m=>m[1])];
 if(refs.length!==18)throw Error('missing destinations');
 for(let ref of refs)if(!fs.statSync(path.join(directory,ref)).size)throw Error(ref);
 count+=refs.length
}
console.log(items.length,'cases',count,'gallery links checked');
