const fs = require('node:fs');
const vm = require('node:vm');
const esbuild = require('esbuild');
const read = name => fs.readFileSync('node_modules/' + name, 'utf8');
const pkg = name => JSON.parse(read(name + '/package.json'));
const js = file => read(file).replace(/^\/\/# sourceMappingURL=.*$/gm, '').trim();
const dist = 'dist/';
fs.mkdirSync(dist + 'fonts', {recursive:true});
const langs = ['powershell', 'latex', 'matlab', 'dockerfile', 'cmake', 'julia', 'scala', 'protobuf', 'dos'];
const tex = esbuild.transformSync(js('markdown-it-texmath/texmath.js') + '\nwindow.texmath=texmath;', {
    minify:true, format:'iife', legalComments:'none', target:'es2020'
}).code;
const modules = [
    js('markdown-it/dist/browser/markdown-it.umd.min.js'),
    js('katex/dist/katex.min.js'),
    tex,
    js('@highlightjs/cdn-assets/highlight.min.js'),
    ...langs.map(lang => js('@highlightjs/cdn-assets/languages/' + lang + '.min.js')),
    'window.hljs=hljs',
    js('dompurify/dist/purify.min.js')
];
const vendor = '/*! Offline reader libraries. See THIRD-PARTY-NOTICES.txt. */\n' +
    '(function(window,module,exports,define){\n' + modules.join('\n;\n') + '\n})(window);\n';
if (/<\/script/i.test(vendor)) throw new Error('unsafe for inline script');
fs.writeFileSync(dist+'vendor.min.js',vendor);
const css=read('katex/dist/katex.min.css').replace(/,url\(fonts\/[^)]+\.(?:woff|ttf)\) format\("[^"]+"\)/g, '');
const fonts=[...css.matchAll(/url\(([^)]+)\)/g)].map(m=>m[1]);
if(fonts.length!==20 || fonts.some(x=>!x.endsWith('.woff2'))) throw new Error('Invalid font list');
for (const file of fonts) fs.copyFileSync('node_modules/katex/dist/'+file, dist+file);
fs.writeFileSync(dist+'katex.min.css',css);
for (const file of ['github.min.css','github-dark.min.css']) fs.copyFileSync('node_modules/@highlightjs/cdn-assets/styles/'+file,dist+file);
const licenses = ['markdown-it','markdown-it-texmath','katex','@highlightjs/cdn-assets','dompurify','entities','linkify-it','mdurl','punycode.js','uc.micro'];
const notices = licenses.map(name=>{
  const m=pkg(name);
  const filename=fs.readdirSync('node_modules/'+name).find(x=>/^licen[cs]e(-mit)?(\.txt)?$/i.test(x));
  return [name+' '+m.version, 'https://www.npmjs.com/package/'+name+'/v/'+m.version, '',read(name+'/'+filename).trim()].join('\n');
});
fs.writeFileSync(dist+'THIRD-PARTY-NOTICES.txt',notices.join('\n\n--------------------\n\n')+'\n');
const ctx={console};ctx.window=ctx.self=ctx;
vm.runInNewContext(vendor,ctx,{filename:'vendor.min.js'});
const {markdownit, texmath, katex, hljs, DOMPurify}=ctx;
console.log('KaTeX',katex.version,'DOMPurify',DOMPurify.version,'HLJS',hljs.versionString,hljs.listLanguages().length);
const md=markdownit({html:false,linkify:true,highlight:(s,lang)=>hljs.getLanguage(lang)?hljs.highlight(s,{language:lang,ignoreIllegals:true}).value:''})
 .use(texmath,{engine:katex,delimiters:['dollars','brackets'],katexOptions:{throwOnError:false,trust:false,output:'html'}});
const output=md.render(['行内 $y=2x$ 和 \\(a^2+b^2=c^2\\)','', '$$\\int_0^1 x\\,dx$$', '', '\\[a+b\\]','', '```python', 'print(2+2)', '```', '<a>'].join('\n'));
console.log(output.length, output.match(/class="katex"/g)?.length, output.match(/class="katex-display"/g)?.length);
if((output.match(/class="katex"/g)||[]).length!==4||!output.includes('hljs-')||!output.includes('&lt;a&gt;')) throw new Error('Render failed');
console.log('Render passed');
