"""Collect the authored place meshes and leave stable art references in the layout."""

def collect(sites, build):
    sheets={}
    def visit(node,path):
        if isinstance(node,list):
            if node and isinstance(node[0],dict) and 'triangles' in node[0] and 'material' in node[0]:
                sheets[path]=node
                return path
            return [visit(value,f'{path}.{i}') for i,value in enumerate(node)]
        if isinstance(node,dict):
            return {k:visit(v,path+'.'+k) for k,v in node.items()}
        return node
    lamps={}
    for site in sites:
        key=site['id']
        if key not in ('boiler','rooftops','owlpost'):continue
        group='owl' if key=='owlpost' else 'route'
        lamps[key]=site[group]['lamps']
        site['parts']=visit(site['parts'],key)
        site[group]=visit(site[group],key)
    if build:build(sheets,lamps)
