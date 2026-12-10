// Lijep prikaz linka na Facebooku/WhatsAppu/Viberu: crawleri ne izvršavaju Angular,
// pa za /products/:id ovdje u index.html upisujemo naziv, opis, cijenu i sliku biljke.
// Ostale putanje i obični posjetioci dobijaju statičke fajlove bez ikakve promjene.

const BOT_UA = /facebookexternalhit|facebot|meta-externalagent|twitterbot|whatsapp|viber|telegrambot|slackbot|discordbot|linkedinbot|skypeuripreview|pinterest|redditbot|applebot|googlebot|bingbot|embedly|iframely/i;
const PRODUCT_PATH = /^\/products\/(\d{1,9})\/?$/;
const CACHE_SECONDS = 3600;

export default {
  async fetch(request, env, ctx) {
    const url = new URL(request.url);
    const match = url.pathname.match(PRODUCT_PATH);
    const ua = request.headers.get('user-agent') || '';

    const assetResponse = await env.ASSETS.fetch(request);
    if (!match || request.method !== 'GET' || !BOT_UA.test(ua)) return assetResponse;

    const product = await loadProduct(match[1], env, ctx);
    if (!product) return assetResponse;
    return rewrite(assetResponse, product, url);
  }
};

async function loadProduct(id, env, ctx) {
  const apiBase = (env.API_BASE || 'https://carolija.onrender.com').replace(/\/$/, '');
  const apiUrl = `${apiBase}/api/products/${id}`;
  const cache = caches.default;
  const cacheKey = new Request(apiUrl);

  const cached = await cache.match(cacheKey);
  if (cached) return cached.json().catch(() => null);

  try {
    // Render (besplatni plan) se zna buditi; crawler ne čeka beskonačno.
    const res = await fetch(apiUrl, { signal: AbortSignal.timeout(8000), headers: { accept: 'application/json' } });
    if (!res.ok) return null;
    const product = await res.json();
    const toCache = new Response(JSON.stringify(product), {
      headers: { 'content-type': 'application/json', 'cache-control': `public, max-age=${CACHE_SECONDS}` }
    });
    ctx.waitUntil(cache.put(cacheKey, toCache));
    return product;
  } catch {
    return null;
  }
}

export function shareImage(product, origin) {
  const images = product.productImages || [];
  const main = (images.find(i => i.isMain) || images[0] || {}).imageUrl;
  if (!main) return `${origin}/og-default.png`;
  // Cloudinary: izreži na 1200×630 (format koji Facebook prikazuje kao veliku karticu).
  if (main.includes('res.cloudinary.com') && main.includes('/image/upload/')) {
    return main
      .replace('/image/upload/f_auto,q_auto/', '/image/upload/')
      .replace('/image/upload/', '/image/upload/c_fill,g_auto,w_1200,h_630,q_auto,f_jpg/');
  }
  return main;
}

export function describe(product) {
  const price = Number(product.productPrice || 0).toFixed(2).replace('.', ',');
  const variants = product.variants || [];
  const pricePart = variants.length ? `od ${price} KM (${variants.map(v => v.name).join(', ')})` : `${price} KM`;
  const stockPart = product.stockQuantity > 0 ? 'Na stanju' : 'Trenutno rasprodano';
  const text = (product.productDescription || '').replace(/\s+/g, ' ').trim();
  const short = text.length > 160 ? text.slice(0, 157).replace(/\s\S*$/, '') + '…' : text;
  return `${pricePart} · ${stockPart}. ${short}`.trim();
}

function rewrite(response, product, url) {
  const title = `${product.productName} · Čarolija`;
  const description = describe(product);
  const image = shareImage(product, url.origin);
  const pageUrl = `${url.origin}/products/${product.productId}`;
  const price = Number(product.productPrice || 0).toFixed(2);

  const set = (attr, key, value) => ({
    element(el) { if (el.getAttribute(attr) === key) el.setAttribute('content', value); }
  });

  const headers = new Headers(response.headers);
  headers.set('cache-control', 'public, max-age=300');
  headers.delete('content-length');

  return new HTMLRewriter()
    .on('title', { element(el) { el.setInnerContent(title); } })
    .on('meta[name="description"]', set('name', 'description', description))
    .on('meta[property^="og:"]', {
      element(el) {
        const map = { 'og:title': title, 'og:description': description, 'og:image': image, 'og:url': pageUrl, 'og:type': 'product', 'og:image:alt': product.productName };
        const key = el.getAttribute('property');
        if (key in map) el.setAttribute('content', map[key]);
      }
    })
    .on('meta[name^="twitter:"]', {
      element(el) {
        const map = { 'twitter:title': title, 'twitter:description': description, 'twitter:image': image };
        const key = el.getAttribute('name');
        if (key in map) el.setAttribute('content', map[key]);
      }
    })
    .on('head', {
      element(el) {
        el.append(`<meta property="product:price:amount" content="${price}"><meta property="product:price:currency" content="BAM"><link rel="canonical" href="${pageUrl}">`, { html: true });
      }
    })
    .transform(new Response(response.body, { status: response.status, headers }));
}
