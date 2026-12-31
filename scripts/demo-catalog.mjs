// What scripts/demo-products.mjs adds: categories, brands, and the parts that products and their pictures are made of.

export const BRANDS = [
  { name: 'Nilora', nameAr: 'نيلورا' },
  { name: 'Zahrawy', nameAr: 'زهراوي' },
  { name: 'Delta Lane', nameAr: 'دلتا لين' },
  { name: 'Qamaria', nameAr: 'قمرية' },
  { name: 'Volt & Co', nameAr: 'فولت' },
  { name: 'Sahara Peak', nameAr: 'صحارى بيك' },
  { name: 'Lotus Home', nameAr: 'لوتس هوم' },
  { name: 'Marsa', nameAr: 'مرسى' },
];

export const STYLES = [
  { name: 'Classic', nameAr: 'كلاسيك', price: 1, background: '#f3efe6' },
  { name: 'Basic', nameAr: 'بيسك', price: 0.8, background: '#eef1f4' },
  { name: 'Modern', nameAr: 'مودرن', price: 1.15, background: '#e8f1ee' },
  { name: 'Premium', nameAr: 'بريميوم', price: 1.5, background: '#f4ece9' },
  { name: 'Limited', nameAr: 'ليمتد', price: 1.8, background: '#eeebf5' },
];

/** With the fill, and a darker one for details. */
export const COLORS = [
  { name: 'Black', nameAr: 'أسود', fill: '#33373d', dark: '#17191c' },
  { name: 'Navy', nameAr: 'كحلي', fill: '#2c4a7c', dark: '#1a2f54' },
  { name: 'Green', nameAr: 'أخضر', fill: '#2f8a6b', dark: '#1c5c46' },
  { name: 'Red', nameAr: 'أحمر', fill: '#cf4a48', dark: '#93302f' },
  { name: 'Beige', nameAr: 'بيج', fill: '#cfae82', dark: '#9a7b52' },
];

const CLOTHES = ['S', 'M', 'L', 'XL'];
const SHOES = ['40', '41', '42', '43'];

/** Prices are in pounds. A drawing has 400 by 400 units, and gets the two colors. */
export const DEPARTMENTS = [
  {
    name: 'Men', nameAr: 'رجالي', slug: 'men',
    types: [
      { code: 'TSH', name: 'T-Shirts', nameAr: 'تيشيرتات', one: 'Cotton T-Shirt', oneAr: 'تيشيرت قطن', price: 280, sizes: CLOTHES,
        draw: (c, d) => `<path d="M140 80 60 125 90 195 125 178V320H275V178L310 195 340 125 260 80Q200 125 140 80Z" fill="${c}"/><path d="M140 80Q200 125 260 80" fill="none" stroke="${d}" stroke-width="10"/>` },
      { code: 'SHR', name: 'Shirts', nameAr: 'قمصان', one: 'Linen Shirt', oneAr: 'قميص كتان', price: 520, sizes: CLOTHES,
        draw: (c, d) => `<path d="M150 75 75 110 50 285 95 292 125 190V330H275V190L305 292 350 285 325 110 250 75Z" fill="${c}"/><path d="M150 75 200 125 250 75 200 90Z" fill="${d}"/><path d="M200 125V330" stroke="${d}" stroke-width="5"/>${[160, 205, 250, 295].map((y) => `<circle cx="212" cy="${y}" r="5" fill="#fff"/>`).join('')}` },
      { code: 'HOD', name: 'Hoodies', nameAr: 'هوديز', one: 'Fleece Hoodie', oneAr: 'هودي مبطن', price: 690, sizes: CLOTHES,
        draw: (c, d) => `<path d="M145 95 75 130 50 305 98 312 125 205V335H275V205L302 312 350 305 325 130 255 95Z" fill="${c}"/><path d="M140 105Q145 45 200 45T260 105Q200 165 140 105Z" fill="${d}"/><path d="M155 250H245L262 305H138Z" fill="${d}"/><path d="M185 138V190M215 138V190" stroke="#fff" stroke-width="5"/>` },
      { code: 'TRS', name: 'Trousers', nameAr: 'بناطيل', one: 'Chino Trousers', oneAr: 'بنطلون تشينو', price: 610, sizes: ['30', '32', '34', '36'],
        draw: (c, d) => `<path d="M135 60H265L290 345H220L200 160 180 345H110Z" fill="${c}"/><path d="M135 60H265L267 85H133Z" fill="${d}"/><path d="M200 85V160M150 88 135 125M250 88 265 125" stroke="${d}" stroke-width="5"/>` },
    ],
  },
  {
    name: 'Women', nameAr: 'حريمي', slug: 'women',
    types: [
      { code: 'DRS', name: 'Dresses', nameAr: 'فساتين', one: 'Midi Dress', oneAr: 'فستان ميدي', price: 890, sizes: CLOTHES,
        draw: (c, d) => `<path d="M155 55 165 55Q200 110 235 55L245 55 262 160 240 185 310 345H90L160 185 138 160Z" fill="${c}"/><path d="M158 172H242L240 190H160Z" fill="${d}"/><path d="M175 205 150 345M225 205 250 345" stroke="${d}" stroke-width="4"/>` },
      { code: 'SKT', name: 'Skirts', nameAr: 'جيبات', one: 'Pleated Skirt', oneAr: 'جيبة بليسيه', price: 450, sizes: CLOTHES,
        draw: (c, d) => `<path d="M145 95H255L325 320H75Z" fill="${c}"/><path d="M145 80H255V108H145Z" fill="${d}"/><path d="M165 110 125 318M188 110 175 318M212 110 225 318M235 110 275 318" stroke="${d}" stroke-width="5"/>` },
      { code: 'BLS', name: 'Blouses', nameAr: 'بلوزات', one: 'Satin Blouse', oneAr: 'بلوزة ساتان', price: 480, sizes: CLOTHES,
        draw: (c, d) => `<path d="M145 85Q70 105 55 230L110 250 130 195 120 325H280L270 195 290 250 345 230Q330 105 255 85L200 170Z" fill="${c}"/><path d="M145 85 200 170 255 85" fill="none" stroke="${d}" stroke-width="9"/><path d="M118 300H282" stroke="${d}" stroke-width="5"/>` },
      { code: 'SCF', name: 'Scarves', nameAr: 'إيشاربات', one: 'Cotton Scarf', oneAr: 'إيشارب قطن', price: 190,
        draw: (c, d) => `<path d="M105 120Q200 40 295 120T250 215L280 335H200L190 220Q80 215 105 120Z" fill="${c}"/><path d="M150 130Q200 95 250 130T190 170 150 130Z" fill="${d}"/><path d="M212 235 222 320M238 235 256 320" stroke="${d}" stroke-width="5"/>` },
    ],
  },
  {
    name: 'Shoes and Bags', nameAr: 'أحذية وشنط', slug: 'shoes-and-bags',
    types: [
      { code: 'SNK', name: 'Sneakers', nameAr: 'كوتشيات', one: 'Running Sneakers', oneAr: 'كوتشي جري', price: 1150, sizes: SHOES,
        draw: (c, d) => `<path d="M60 150Q90 175 130 140L215 215Q330 225 345 280H55Z" fill="${c}"/><path d="M50 280H350Q350 312 320 312H75Q50 312 50 280Z" fill="#fff" stroke="${d}" stroke-width="6"/><path d="M150 175 175 150M172 195 197 170M194 215 219 190" stroke="#fff" stroke-width="8"/>` },
      { code: 'BOT', name: 'Boots', nameAr: 'بوتات', one: 'Leather Boots', oneAr: 'بوت جلد', price: 1650, sizes: SHOES,
        draw: (c, d) => `<path d="M115 65H225V215Q320 225 325 300H115Z" fill="${c}"/><path d="M108 300H332V330H108Z" fill="${d}"/><path d="M115 65H225V95H115Z" fill="${d}"/><path d="M185 125H225M185 155H225M185 185H225" stroke="#fff" stroke-width="7"/>` },
      { code: 'BPK', name: 'Backpacks', nameAr: 'شنط ظهر', one: 'Travel Backpack', oneAr: 'شنطة ظهر للسفر', price: 780,
        draw: (c, d) => `<path d="M165 85Q165 45 200 45T235 85" fill="none" stroke="${d}" stroke-width="14"/><rect x="105" y="80" width="190" height="260" rx="55" fill="${c}"/><rect x="130" y="215" width="140" height="95" rx="16" fill="${d}"/><path d="M130 160H270M150 245H250" stroke="#fff" stroke-width="6"/>` },
      { code: 'HBG', name: 'Handbags', nameAr: 'شنط يد', one: 'Leather Handbag', oneAr: 'شنطة يد جلد', price: 940,
        draw: (c, d) => `<path d="M140 170Q140 70 200 70T260 170" fill="none" stroke="${d}" stroke-width="14"/><path d="M95 160H305L330 325H70Z" fill="${c}"/><path d="M95 160H305L311 205Q200 260 89 205Z" fill="${d}"/><circle cx="200" cy="232" r="11" fill="#f2c14e"/>` },
    ],
  },
  {
    name: 'Electronics', nameAr: 'إلكترونيات', slug: 'electronics',
    types: [
      { code: 'HPH', name: 'Headphones', nameAr: 'سماعات رأس', one: 'Wireless Headphones', oneAr: 'سماعة رأس لاسلكية', price: 1350,
        draw: (c, d) => `<path d="M95 230V200Q95 85 200 85T305 200V230" fill="none" stroke="${d}" stroke-width="20"/><rect x="70" y="205" width="62" height="115" rx="26" fill="${c}"/><rect x="268" y="205" width="62" height="115" rx="26" fill="${c}"/>` },
      { code: 'WCH', name: 'Smart Watches', nameAr: 'ساعات ذكية', one: 'Smart Watch', oneAr: 'ساعة ذكية', price: 1900,
        draw: (c, d) => `<path d="M155 45H245L255 130H145ZM145 270H255L245 355H155Z" fill="${c}"/><rect x="120" y="115" width="160" height="170" rx="38" fill="${d}"/><rect x="136" y="131" width="128" height="138" rx="26" fill="#0d1117"/><path d="M200 165V202L225 218" stroke="#7fe3c0" stroke-width="8" fill="none"/>` },
      { code: 'SPK', name: 'Speakers', nameAr: 'سبيكرات', one: 'Bluetooth Speaker', oneAr: 'سبيكر بلوتوث', price: 990,
        draw: (c, d) => `<rect x="115" y="55" width="170" height="290" rx="30" fill="${c}"/><circle cx="200" cy="240" r="62" fill="${d}"/><circle cx="200" cy="240" r="26" fill="${c}"/><circle cx="200" cy="120" r="30" fill="${d}"/>` },
      { code: 'KEY', name: 'Keyboards', nameAr: 'كيبوردات', one: 'Mechanical Keyboard', oneAr: 'كيبورد ميكانيكال', price: 1480,
        draw: (c, d) => `<rect x="40" y="130" width="320" height="150" rx="18" fill="${d}"/>${[0, 1, 2].map((row) => Array.from({ length: 9 }, (_, i) => `<rect x="${55 + i * 33}" y="${145 + row * 32}" width="26" height="25" rx="5" fill="${c}" stroke="#ffffff55"/>`).join('')).join('')}<rect x="121" y="241" width="158" height="25" rx="5" fill="${c}" stroke="#ffffff55"/>` },
    ],
  },
  {
    name: 'Home', nameAr: 'المنزل', slug: 'home',
    types: [
      { code: 'MUG', name: 'Mugs', nameAr: 'مجات', one: 'Ceramic Mug', oneAr: 'مج سيراميك', price: 120,
        draw: (c, d) => `<path d="M270 155H300Q345 155 345 210T300 265H270" fill="none" stroke="${d}" stroke-width="20"/><path d="M95 115H280V285Q280 320 245 320H130Q95 320 95 285Z" fill="${c}"/><ellipse cx="187" cy="115" rx="93" ry="20" fill="${d}"/>` },
      { code: 'LMP', name: 'Lamps', nameAr: 'أباجورات', one: 'Table Lamp', oneAr: 'أباجورة مكتب', price: 560,
        draw: (c, d) => `<path d="M145 65H255L305 205H95Z" fill="${c}"/><path d="M200 205V310" stroke="${d}" stroke-width="16"/><path d="M130 335Q130 305 200 305T270 335Z" fill="${d}"/><ellipse cx="200" cy="207" rx="105" ry="10" fill="#ffe29a"/>` },
      { code: 'CSH', name: 'Cushions', nameAr: 'مخدات ديكور', one: 'Velvet Cushion', oneAr: 'مخدة قطيفة', price: 230,
        draw: (c, d) => `<path d="M75 75Q200 105 325 75 295 200 325 325 200 295 75 325 105 200 75 75Z" fill="${c}"/><path d="M200 92V308M92 200H308" stroke="${d}" stroke-width="5"/><circle cx="200" cy="200" r="14" fill="${d}"/>` },
      { code: 'VAS', name: 'Vases', nameAr: 'فازات', one: 'Decor Vase', oneAr: 'فازة ديكور', price: 340,
        draw: (c, d) => `<path d="M200 150Q190 80 150 45M200 150V35M200 150Q212 85 255 55" stroke="#5d8a55" stroke-width="7" fill="none"/><circle cx="150" cy="45" r="17" fill="#f2c14e"/><circle cx="200" cy="35" r="17" fill="#f2c14e"/><circle cx="255" cy="55" r="17" fill="#f2c14e"/><path d="M165 140H235L225 185Q300 230 255 345H145Q100 230 175 185Z" fill="${c}"/><path d="M122 255H278" stroke="${d}" stroke-width="12"/>` },
    ],
  },
  {
    name: 'Sports and Kids', nameAr: 'رياضة وأطفال', slug: 'sports-and-kids',
    types: [
      { code: 'BTL', name: 'Water Bottles', nameAr: 'زجاجات مياه', one: 'Steel Water Bottle', oneAr: 'زجاجة مياه ستيل', price: 260,
        draw: (c, d) => `<rect x="165" y="45" width="70" height="50" rx="10" fill="${d}"/><path d="M160 100H240Q270 120 270 155V325Q270 350 245 350H155Q130 350 130 325V155Q130 120 160 100Z" fill="${c}"/><path d="M130 190H270M130 290H270" stroke="${d}" stroke-width="6"/><path d="M155 165V310" stroke="#ffffff66" stroke-width="9"/>` },
      { code: 'CAP', name: 'Caps', nameAr: 'كابات', one: 'Sports Cap', oneAr: 'كاب رياضي', price: 210,
        draw: (c, d) => `<path d="M80 240Q80 110 190 110T300 240Z" fill="${c}"/><path d="M80 240H300Q365 250 370 275 230 255 80 262Z" fill="${d}"/><path d="M190 110Q150 160 150 240M190 110Q235 160 235 240" stroke="${d}" stroke-width="5" fill="none"/><circle cx="190" cy="108" r="10" fill="${d}"/>` },
      { code: 'MAT', name: 'Yoga Mats', nameAr: 'مات يوجا', one: 'Yoga Mat', oneAr: 'مات يوجا', price: 390,
        draw: (c, d) => `<path d="M125 85H330V290H125Z" fill="${c}"/><rect x="70" y="70" width="68" height="260" rx="34" fill="${d}"/><path d="M150 110H310M150 265H310" stroke="#ffffff66" stroke-width="6"/><circle cx="104" cy="104" r="15" fill="${c}"/>` },
      { code: 'BAL', name: 'Balls', nameAr: 'كور', one: 'Training Football', oneAr: 'كورة تدريب', price: 320,
        draw: (c, d) => `<circle cx="200" cy="200" r="138" fill="#fff" stroke="${d}" stroke-width="7"/><path d="M200 145 252 183 232 245H168L148 183Z" fill="${c}"/><path d="M200 145V64M252 183 330 158M232 245 280 308M168 245 120 308M148 183 70 158" stroke="${d}" stroke-width="7"/><path d="M168 66 200 90 232 66ZM322 140 308 175 334 205ZM78 140 92 175 66 205ZM258 324 270 290 306 288ZM142 324 130 290 94 288Z" fill="${c}"/>` },
      { code: 'BLK', name: 'Toys', nameAr: 'ألعاب', one: 'Building Blocks Set', oneAr: 'طقم مكعبات', price: 430,
        draw: (c, d) => `<rect x="60" y="215" width="130" height="120" rx="8" fill="${c}"/><rect x="205" y="215" width="130" height="120" rx="8" fill="${d}"/><rect x="132" y="85" width="130" height="120" rx="8" fill="#f2c14e"/><g fill="#ffffff55"><circle cx="100" cy="275" r="17"/><circle cx="150" cy="275" r="17"/><circle cx="245" cy="275" r="17"/><circle cx="295" cy="275" r="17"/><circle cx="172" cy="145" r="17"/><circle cx="222" cy="145" r="17"/></g>` },
    ],
  },
];
