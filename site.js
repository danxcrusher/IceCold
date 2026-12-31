{
// The two links of the page. Put the address of the Android app between the quotes when it is online.
const WEB = 'play/';
const ANDROID = 'https://github.com/danxcrusher/IceCold/releases/latest/download/IceCold.apk';

const $ = id => document.getElementById(id), all = s => [...document.querySelectorAll(s)];
const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;

for (const a of all('[data-play]')) a.href = WEB;
for (const a of all('[data-android]')) {
  if (ANDROID) a.href = ANDROID;
  else { a.textContent = 'Android app coming soon'; a.classList.add('soon'); }
}

// Guns, from small to big. The numbers are the ones in the game.
const guns = [
  ['Machine Pistol', 'MachinePistol', '#2fb5b5', 7, 40, .08, 1], ['Fast Rifle', 'FastRifle', '#dcb92c', 10, 30, .12], ['Assault Rifle', 'AssaultRifle', '#1fa566', 14, 30, .2],
  ['Quick Pistol', 'QuickPistol', '#8fc02c', 16, 15, .25, 1], ['Revolver', 'Pistol', '#e0982a', 20, 6, .4, 1], ['Heavy Rifle', 'HeavyRifle', '#d8302b', 22, 20, .45],
  ['Quick Sniper', 'LightSniper', '#e83f92', 40, 8, 1], ['Grenade Launcher', 'GrenadeLauncher', '#9238d8', 45, 6, 1.3], ['Royal Sniper', 'RoyalSniper', '#6a35d6', 60, 10, 2],
  ['Heavy Sniper', 'Sniper', '#2a55e0', 80, 5, 3], ['Big Launcher', 'BigLauncher', '#ee8a26', 80, 1, 3]
];
const reel = $('reel');
reel.innerHTML = guns.map(([name, file, colour, damage, shots, push, short]) => `<article class="gun${short ? ' short' : ''}" style="--c:${colour}">
  <img src="img/g_${file}.webp" alt="" loading="lazy"><div><h3>${name}</h3><p>${damage} damage<br>${shots === 1 ? '1 shot' : shots + ' shots'} before a reload<br>Pushes ${push < 1 ? Math.round(push * 100) + ' cm' : push + ' m'}</p></div></article>`).join('');
const card = () => reel.firstElementChild.offsetWidth;
const turn = by => reel.scrollBy({ left: by * card(), behavior: calm ? 'auto' : 'smooth' });
$('gunback').onclick = () => turn(-1);
$('gunnext').onclick = () => turn(1);
reel.onkeydown = e => { const by = { ArrowLeft: -1, ArrowRight: 1 }[e.key]; if (by) { e.preventDefault(); turn(by); } };
reel.scrollLeft = card() * 5;

// Slides
const slides = [...$('slides').children];
let at = 0, seen = false;
const play = () => slides.forEach((s, i) => { const v = s.querySelector('video'); if (v) i === at && seen && !calm ? v.play().catch(() => {}) : v.pause(); });
const go = by => { slides[at].classList.remove('on'); at = (at + by + slides.length) % slides.length; slides[at].classList.add('on'); play(); };
$('back').onclick = () => go(-1);
$('next').onclick = () => go(1);
const watchSlides = new IntersectionObserver(e => { seen = e[0].isIntersecting; play(); }, { threshold: .2 });
watchSlides.observe($('slides'));

// The standing yeti turns slowly from side to side: 72 pictures of the 3D model in one file
const stand = $('standing'), pen = stand.getContext('2d'), views = new Image();
let turning = false, shown = -1, began = 0;
const pose = n => { if (n === shown) return; shown = n; pen.clearRect(0, 0, 300, 554); pen.drawImage(views, n % 9 * 300, Math.floor(n / 9) * 554, 300, 554, 0, 0, 300, 554); };
const sway = t => { if (!turning) return; pose(Math.round(35.5 + Math.sin((t - began) / 1000) * 35.5)); requestAnimationFrame(sway); };
let near = false;
const start = () => { if (!views.complete || !views.naturalWidth) return; if (calm) return pose(36); if (near && !turning) { turning = true; began ||= performance.now(); requestAnimationFrame(sway); } else if (!near) turning = false; };
views.onload = start;
const watchYeti = new IntersectionObserver(e => { near = e[0].isIntersecting; if (near && !views.src) views.src = 'img/yeti3d.webp'; start(); }, { rootMargin: '300px' });
watchYeti.observe(stand);

// Film window: the fight first, then the avalanche
const film = $('film'), screen = $('filmvideo'), reels = ['media/fight.mp4', 'media/avalanche.mp4'];
let part = 0;
const roll = () => { screen.src = reels[part]; screen.play().catch(() => {}); };
$('watch').onclick = () => { part = 0; film.showModal(); roll(); };
screen.onended = () => { part = (part + 1) % reels.length; roll(); };
$('shut').onclick = () => film.close();
film.onclick = e => { if (e.target === film) film.close(); };
film.onclose = () => screen.pause();

// Music
const music = $('music'), sound = $('sound');
music.volume = .45;
sound.setAttribute('aria-label', 'Music');
sound.onclick = async () => {
  if (music.paused) { try { await music.play(); } catch { return; } } else music.pause();
  sound.setAttribute('aria-pressed', !music.paused);
  sound.lastElementChild.textContent = music.paused ? 'Music off' : 'Music on';
};

// Row of pine trees in front of the moon
let line = 'M0 170', x = -20, n = 0;
while (x < 1460) {
  const h = 46 + (Math.sin(n * 2.3) + 1) * 30 + Math.abs(x + 30 - 720) / 14, w = h * .42, y = 158 - h;
  line += `L${x} 158L${x + w * .3} ${y + h * .62}L${x + w * .16} ${y + h * .62}L${x + w * .38} ${y + h * .3}L${x + w * .27} ${y + h * .3}L${x + w * .5} ${y}L${x + w * .73} ${y + h * .3}L${x + w * .62} ${y + h * .3}L${x + w * .84} ${y + h * .62}L${x + w * .7} ${y + h * .62}L${x + w} 158`;
  x += w * .8; n++;
}
$('pines').setAttribute('d', line + 'L1460 170Z');

// Falling snow, only while the top of the page is on the screen
const snow = $('snow'), g = snow.getContext('2d');
let flakes = [], falling = false, last = 0;
const size = () => {
  snow.width = snow.clientWidth; snow.height = snow.clientHeight;
  flakes = Array.from({ length: Math.min(130, snow.width / 9) }, () => ({ x: Math.random() * snow.width, y: Math.random() * snow.height, r: .8 + Math.random() ** 3 * 4.5, s: Math.random() * 6 }));
  draw(0);
};
const draw = dt => {
  g.clearRect(0, 0, snow.width, snow.height); g.fillStyle = '#fff';
  for (const f of flakes) {
    f.y += (18 + f.r * 16) * dt; f.s += dt; f.x += (Math.sin(f.s) * 12 - 10) * dt;
    if (f.y > snow.height + 6) f.y = -6; if (f.x < -6) f.x = snow.width + 6;
    g.globalAlpha = f.r > 3 ? .5 : .85; g.beginPath(); g.arc(f.x, f.y, f.r, 0, 7); g.fill();
  }
};
const tick = t => { if (!falling) return; draw(Math.min(.05, (t - last) / 1000)); last = t; requestAnimationFrame(tick); };
const sized = new ResizeObserver(size); sized.observe(snow);
const watchSnow = new IntersectionObserver(e => { const on = e[0].isIntersecting && !calm; if (on && !falling) { falling = true; last = performance.now(); requestAnimationFrame(tick); } falling = on; });
watchSnow.observe(snow);
}
