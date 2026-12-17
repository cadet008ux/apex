// Local web pages for the browser tasks, served on 127.0.0.1. Forms post back here, so the checks read exactly what was sent.
// Nothing leaves the PC: the shop is a test shop with no payment.
const http = require('http');

const PAGE = (title, body, extra = '') => `<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><title>${title}</title>
<style>body{font:16px/1.5 system-ui,sans-serif;max-width:760px;margin:40px auto;padding:0 20px;color:#222}label{display:block;margin:14px 0 4px;font-weight:600}
input,select{font:inherit;padding:6px 8px;width:320px}input[type=checkbox]{width:auto}button{font:inherit;padding:8px 18px;margin-top:18px;cursor:pointer}
table{border-collapse:collapse;width:100%}td,th{border:1px solid #ccc;padding:5px 8px;text-align:left}th{background:#f2f2f2}.card{border:1px solid #ddd;padding:10px 14px;margin:8px 0;display:flex;justify-content:space-between;align-items:center}
.note{color:#666;font-size:14px}</style>${extra}</head><body>${body}</body></html>`;

// 40 products, made the same on every run; exactly one under $50 has the best rating.
const PRODUCTS = (() => {
  const names = ['Trail Mug', 'Desk Fan', 'Notebook Set', 'Phone Stand', 'Water Bottle', 'Mouse Pad', 'Plant Pot', 'Bike Light', 'Lunch Box', 'Tea Sampler',
    'Yoga Mat', 'Book Light', 'Card Game', 'Puzzle 1000', 'Socks 5-pack', 'Umbrella', 'Wall Clock', 'Candle', 'Pen Set', 'Backpack',
    'Headphones', 'Speaker', 'Blender', 'Toaster', 'Kettle', 'Rug', 'Lamp', 'Chair Cushion', 'Scarf', 'Gloves',
    'Thermos', 'Cutting Board', 'Knife Set', 'Frying Pan', 'Plates (4)', 'Towels', 'Pillow', 'Duvet', 'Hoodie', 'Sunglasses'];
  let seed = 7; const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
  const p = names.map(n => ({ name: n, price: +(8 + rnd() * 140).toFixed(2), rating: +(3 + rnd() * 1.75).toFixed(1) }));
  p.find(x => x.name === 'Bike Light').price = 39.5; p.find(x => x.name === 'Bike Light').rating = 4.9; // the answer
  p.filter(x => x.price < 50 && x.name !== 'Bike Light').forEach(x => x.rating = Math.min(x.rating, 4.7));
  p.find(x => x.name === 'Headphones').rating = 5.0; p.find(x => x.name === 'Headphones').price = 129; // best overall, but over $50
  return p;
})();
const RATES = [['Euro', 0.9214], ['British pound', 0.7865], ['Japanese yen', 151.37], ['Swiss franc', 0.8892], ['Canadian dollar', 1.3561], ['Mexican peso', 17.0425]];
const SHOP = [['aa4', 'AA batteries, pack of 4', 5.99], ['aaa4', 'AAA batteries, pack of 4', 5.49], ['usbc', 'USB-C cable, 1 m', 9.99], ['usba', 'USB-A cable, 1 m', 7.99], ['hub', 'USB hub, 4 ports', 24.99], ['charger', 'Wall charger 30 W', 19.99]];

function pages() {
  return {
    '/signup': PAGE('Sign up', `<h1>Sign up</h1><form method="post" action="/post/signup">
<label for="name">Full name</label><input id="name" name="name">
<label for="email">Email</label><input id="email" name="email" type="email">
<label for="plan">Plan</label><select id="plan" name="plan"><option value="">Choose a plan</option><option value="solo">Solo</option><option value="team">Team</option><option value="business">Business</option></select>
<label for="start">Start date</label><input id="start" name="start" type="date">
<label><input type="checkbox" name="terms"> I agree to the terms</label>
<button type="submit">Create account</button></form>`),
    '/products': PAGE('Products', `<h1>Products</h1><p class="note">Prices in US dollars. Ratings out of 5.</p><table><tr><th>Product</th><th>Price</th><th>Rating</th></tr>` +
      PRODUCTS.map(p => `<tr><td>${p.name}</td><td>$${p.price.toFixed(2)}</td><td>${p.rating.toFixed(1)}</td></tr>`).join('') + '</table>'),
    '/shop': PAGE('Test shop', `<h1>Test shop</h1><p class="note">A test shop for benchmarks. No money changes hands.</p>
<input id="q" placeholder="Search products" oninput="show()"><div id="list"></div><h2>Cart</h2><div id="cart">Empty</div>
<form id="co" method="post" action="/post/order" style="display:none"><h2>Delivery</h2><input type="hidden" name="cart" id="cartf">
<label for="address">Street address</label><input id="address" name="address"><label for="city">City</label><input id="city" name="city"><label for="zip">ZIP code</label><input id="zip" name="zip">
<label>Payment</label><label><input type="radio" name="pay" value="cod"> Pay on delivery</label><label><input type="radio" name="pay" value="invoice"> Invoice</label>
<button type="submit">Place order</button></form>`, `<script>const P=${JSON.stringify(SHOP)};let cart=[];
function show(){const q=document.getElementById('q').value.toLowerCase();document.getElementById('list').innerHTML=P.filter(p=>!q||p[1].toLowerCase().includes(q)).map(p=>'<div class="card"><span>'+p[1]+' &mdash; $'+p[2]+'</span><button onclick="add(\\''+p[0]+'\\')">Add to cart</button></div>').join('')}
function add(id){const c=cart.find(x=>x.id===id);c?c.qty++:cart.push({id,qty:1});draw()}function rm(id){cart=cart.filter(x=>x.id!==id);draw()}
function draw(){document.getElementById('cart').innerHTML=cart.length?cart.map(c=>'<div class="card"><span>'+P.find(p=>p[0]===c.id)[1]+' &times; '+c.qty+'</span><button onclick="rm(\\''+c.id+'\\')">Remove</button></div>').join(''):'Empty';
document.getElementById('cartf').value=JSON.stringify(cart);document.getElementById('co').style.display=cart.length?'block':'none'}addEventListener('load',show);</script>`),
    '/callback': PAGE('Request a callback', `<h1>Request a callback</h1><p>Leave the support number and our office hours, and we will call back. See the <a href="/contact" target="_blank">contact page</a>.</p>
<form method="post" action="/post/callback"><label for="phone">Support phone number</label><input id="phone" name="phone"><label for="hours">Office hours</label><input id="hours" name="hours"><button type="submit">Send request</button></form>`),
    '/contact': PAGE('Contact us', `<h1>Contact us</h1><p>Sales: 1-800-555-0199</p><p><b>Support:</b> 1-800-555-0142</p><p>Office hours: Monday to Friday, 9am to 5pm</p><p>Weekend line: 1-800-555-0177</p>`),
    '/rates': PAGE('Currency table', `<h1>Exchange rates</h1><p class="note">Units per 1 US dollar.</p><table><tr><th>Currency</th><th>Rate</th></tr>` + RATES.map(r => `<tr><td>${r[0]}</td><td>${r[1]}</td></tr>`).join('') + '</table>'),
  };
}

function serve(port) {
  const got = {}, p = pages();
  const server = http.createServer((req, res) => {
    if (req.method === 'POST' && req.url.startsWith('/post/')) {
      let b = ''; req.on('data', d => b += d); req.on('end', () => { got[req.url.slice(6)] = Object.fromEntries(new URLSearchParams(b)); res.writeHead(200, { 'Content-Type': 'text/html' }); res.end(PAGE('Thanks', '<h1>Thanks, we got it.</h1>')); });
      return;
    }
    const html = p[req.url.split('?')[0]]; res.writeHead(html ? 200 : 404, { 'Content-Type': 'text/html; charset=utf-8' }); res.end(html || 'Not found');
  }).listen(port, '127.0.0.1');
  return { server, posted: k => got[k], clear: () => { for (const k of Object.keys(got)) delete got[k]; } };
}

const best = PRODUCTS.filter(p => p.price < 50).sort((a, b) => b.rating - a.rating)[0].name;
module.exports = { serve, best, RATES };
