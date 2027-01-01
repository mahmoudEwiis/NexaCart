// What scripts/demo-products.mjs adds: categories, brands, and the parts that products are made of.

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
  { name: 'Classic', nameAr: 'كلاسيك', price: 1 },
  { name: 'Basic', nameAr: 'بيسك', price: 0.8 },
  { name: 'Modern', nameAr: 'مودرن', price: 1.15 },
  { name: 'Premium', nameAr: 'بريميوم', price: 1.5 },
  { name: 'Limited', nameAr: 'ليمتد', price: 1.8 },
];

/** The Arabic name of each color in the photos below. */
export const COLORS_AR = {
  Beige: 'بيج',
  Black: 'أسود',
  Blue: 'أزرق',
  Brown: 'بني',
  Burgundy: 'نبيتي',
  Green: 'أخضر',
  Grey: 'رمادي',
  Multicolor: 'ألوان',
  Navy: 'كحلي',
  Orange: 'برتقالي',
  Pink: 'وردي',
  Purple: 'بنفسجي',
  Red: 'أحمر',
  White: 'أبيض',
  Yellow: 'أصفر',
};

const CLOTHES = ['S', 'M', 'L', 'XL'];
const SHOES = ['40', '41', '42', '43'];

/**
 * Prices are in pounds. Each type has four photos from Unsplash, which are free to use, under the color of what they show:
 * https://images.unsplash.com/photo-<id>. What follows a "?" says which part of the photo to keep.
 */
export const DEPARTMENTS = [
  {
    name: 'Men', nameAr: 'رجالي', slug: 'men',
    types: [
      { code: 'TSH', name: 'T-Shirts', nameAr: 'تيشيرتات', one: 'Cotton T-Shirt', oneAr: 'تيشيرت قطن', price: 280, sizes: CLOTHES,
        photos: {
          Black: '1657364891013-8324e4db9dc9',
          Navy: '1666358070734-b9d6590278c9',
          Green: '1523381294911-8d3cead13475',
          Blue: '1564584217132-2271feaeb3c5',
        } },
      { code: 'SHR', name: 'Shirts', nameAr: 'قمصان', one: 'Linen Shirt', oneAr: 'قميص كتان', price: 520, sizes: CLOTHES,
        photos: {
          Blue: '1623658580851-3b25bf83b4ea',
          White: '1602810316498-ab67cf68c8e1',
          Burgundy: '1602810318660-d2c46b750f88',
          Multicolor: '1652416177102-543b866d39ca',
        } },
      { code: 'HOD', name: 'Hoodies', nameAr: 'هوديز', one: 'Fleece Hoodie', oneAr: 'هودي مبطن', price: 690, sizes: CLOTHES,
        photos: {
          Navy: '1739384994765-d44f7af12029',
          Brown: '1578768079052-aa76e52ff62e',
          White: '1620799140188-3b2a02fd9a77',
          Yellow: '1571821324176-52ff15e96348',
        } },
      { code: 'TRS', name: 'Trousers', nameAr: 'بناطيل', one: 'Chino Trousers', oneAr: 'بنطلون تشينو', price: 610, sizes: ['30', '32', '34', '36'],
        photos: {
          Black: '1718252540511-e958742e4165',
          Beige: '1711443813147-def27861b9af',
          Red: '1590159983013-d4ff5fc71c1d',
          Navy: '1624378440070-950d99e25830',
        } },
    ],
  },
  {
    name: 'Women', nameAr: 'حريمي', slug: 'women',
    types: [
      { code: 'DRS', name: 'Dresses', nameAr: 'فساتين', one: 'Midi Dress', oneAr: 'فستان ميدي', price: 890, sizes: CLOTHES,
        photos: {
          Green: '1685703203919-0c2cfc893c60',
          Red: '1772571157276-a76fa80f2a1a',
          Black: '1519554318711-aaf73ece6ff9',
          Pink: '1782908199925-15d46fd1d9d4',
        } },
      { code: 'SKT', name: 'Skirts', nameAr: 'جيبات', one: 'Pleated Skirt', oneAr: 'جيبة بليسيه', price: 450, sizes: CLOTHES,
        photos: {
          Red: '1789110519584-ce21260be4e6',
          Black: '1789110853398-539d78dd63bc',
          White: '1772723347726-72d9fea730b4',
          Blue: '1789110854735-67c4e4737aa2',
        } },
      { code: 'BLS', name: 'Blouses', nameAr: 'بلوزات', one: 'Satin Blouse', oneAr: 'بلوزة ساتان', price: 480, sizes: CLOTHES,
        photos: {
          White: '1704775988639-e9fe3b7d94fd',
          Black: '1704775983224-43dae05da876',
          Purple: '1704775983658-2773a9c0cce2',
          Blue: '1688351523820-276242387791',
        } },
      { code: 'SCF', name: 'Scarves', nameAr: 'إيشاربات', one: 'Cotton Scarf', oneAr: 'إيشارب قطن', price: 190,
        photos: {
          Red: '1485527691629-8e370684924c',
          Blue: '1667333640077-d9f3fb9003bd',
          Beige: '1491245257527-395e9c480145',
          Multicolor: '1609803384069-19f3e5a70e75',
        } },
    ],
  },
  {
    name: 'Shoes and Bags', nameAr: 'أحذية وشنط', slug: 'shoes-and-bags',
    types: [
      { code: 'SNK', name: 'Sneakers', nameAr: 'كوتشيات', one: 'Running Sneakers', oneAr: 'كوتشي جري', price: 1150, sizes: SHOES,
        photos: {
          White: '1587563871167-1ee9c731aefb',
          Beige: '1603808033192-082d6919d3e1',
          Multicolor: '1560769629-975ec94e6a86',
          Burgundy: '1525966222134-fcfa99b8ae77',
        } },
      { code: 'BOT', name: 'Boots', nameAr: 'بوتات', one: 'Leather Boots', oneAr: 'بوت جلد', price: 1650, sizes: SHOES,
        photos: {
          Brown: '1638609348722-aa2a3a67db26',
          Black: '1605732440685-d0654d81aa30',
          Beige: '1605733160314-4fc7dac4bb16',
          Burgundy: '1706587161985-abec97ad6af8',
        } },
      { code: 'BPK', name: 'Backpacks', nameAr: 'شنط ظهر', one: 'Travel Backpack', oneAr: 'شنطة ظهر للسفر', price: 780,
        photos: {
          Black: '1581605405669-fcdf81165afa',
          Navy: '1553062407-98eeb64c6a62',
          Green: '1591534577302-1696205bb2bc',
          Burgundy: '1622560480654-d96214fdc887',
        } },
      { code: 'HBG', name: 'Handbags', nameAr: 'شنط يد', one: 'Leather Handbag', oneAr: 'شنطة يد جلد', price: 940,
        photos: {
          Yellow: '1640901555383-7335ec5a6476',
          Pink: '1681747685985-a401c271156c',
          Blue: '1751107386020-f8f69ae5c16c',
          Grey: '1605733513597-a8f8341084e6',
        } },
    ],
  },
  {
    name: 'Electronics', nameAr: 'إلكترونيات', slug: 'electronics',
    types: [
      { code: 'HPH', name: 'Headphones', nameAr: 'سماعات رأس', one: 'Wireless Headphones', oneAr: 'سماعة رأس لاسلكية', price: 1350,
        photos: {
          Black: '1618366712010-f4ae9c647dcb',
          Red: '1652383919512-52a1a7f82122',
          Beige: '1545127398-14699f92334b',
          White: '1577174881658-0f30ed549adc',
        } },
      { code: 'WCH', name: 'Smart Watches', nameAr: 'ساعات ذكية', one: 'Smart Watch', oneAr: 'ساعة ذكية', price: 1900,
        photos: {
          Black: '1637160151663-a410315e4e75',
          Green: '1660844817855-3ecc7ef21f12',
          White: '1523275335684-37898b6baf30',
          Brown: '1461141346587-763ab02bced9',
        } },
      { code: 'SPK', name: 'Speakers', nameAr: 'سبيكرات', one: 'Bluetooth Speaker', oneAr: 'سبيكر بلوتوث', price: 990,
        photos: {
          Black: '1529359744902-86b2ab9edaea',
          Grey: '1547052178-7f2c5a20c332',
          White: '1582978571763-2d039e56f0c3',
          Multicolor: '1589256469067-ea99122bbdc4',
        } },
      { code: 'KEY', name: 'Keyboards', nameAr: 'كيبوردات', one: 'Mechanical Keyboard', oneAr: 'كيبورد ميكانيكال', price: 1480,
        photos: {
          Black: '1618384887929-16ec33fab9ef',
          Beige: '1760708551859-6559dc9640b8',
          White: '1595044426077-d36d9236d54a',
          Multicolor: '1601445638532-3c6f6c3aa1d6',
        } },
    ],
  },
  {
    name: 'Home', nameAr: 'المنزل', slug: 'home',
    types: [
      { code: 'MUG', name: 'Mugs', nameAr: 'مجات', one: 'Ceramic Mug', oneAr: 'مج سيراميك', price: 120,
        photos: {
          White: '1520485521983-bfaa0bc6c80e',
          Pink: '1555447014-7ead71574544',
          Beige: '1666445844615-0a3930270f13',
          Green: '1782351076283-73aa35f76058',
        } },
      { code: 'LMP', name: 'Lamps', nameAr: 'أباجورات', one: 'Table Lamp', oneAr: 'أباجورة مكتب', price: 560,
        photos: {
          White: '1773895314378-61929a946fcc',
          Red: '1621177555630-b861919c864f',
          Brown: '1542728928-1413d1894ed1',
          Beige: '1580130281320-0ef0754f2bf7',
        } },
      { code: 'CSH', name: 'Cushions', nameAr: 'مخدات ديكور', one: 'Velvet Cushion', oneAr: 'مخدة قطيفة', price: 230,
        photos: {
          White: '1691256676366-370303d55b61',
          Orange: '1738872601857-fbaaa00717b8',
          Brown: '1781888693414-ab97da521f2c',
          Blue: '1617325710236-4a36d46427c4',
        } },
      { code: 'VAS', name: 'Vases', nameAr: 'فازات', one: 'Decor Vase', oneAr: 'فازة ديكور', price: 340,
        photos: {
          Beige: '1643569556871-91ec60671ed7',
          Pink: '1784901390605-b50174168c40',
          Blue: '1526198049595-f32cde2a219d',
          White: '1612196808214-b8e1d6145a8c',
        } },
    ],
  },
  {
    name: 'Sports and Kids', nameAr: 'رياضة وأطفال', slug: 'sports-and-kids',
    types: [
      { code: 'BTL', name: 'Water Bottles', nameAr: 'زجاجات مياه', one: 'Steel Water Bottle', oneAr: 'زجاجة مياه ستيل', price: 260,
        photos: {
          Green: '1602143407151-7111542de6e8',
          Black: '1683383277379-644816d886e2',
          Blue: '1622398285334-cad8e4052638',
          White: '1585083969600-495ee7e3604b',
        } },
      { code: 'CAP', name: 'Caps', nameAr: 'كابات', one: 'Sports Cap', oneAr: 'كاب رياضي', price: 210,
        photos: {
          Yellow: '1645266729222-17cd32e06fd0?crop=right',
          Navy: '1663280419473-f650ee0fd0b9',
          Grey: '1521369909029-2afed882baee',
          White: '1691256676359-20e5c6d4bc92',
        } },
      { code: 'MAT', name: 'Yoga Mats', nameAr: 'مات يوجا', one: 'Yoga Mat', oneAr: 'مات يوجا', price: 390,
        photos: {
          Pink: '1599447291850-9ea36b0a3d66',
          Green: '1637157216470-d92cd2edb2e8',
          Navy: '1718862403436-616232ec6005',
          Black: '1624651208388-f8726eace8f2',
        } },
      { code: 'BAL', name: 'Balls', nameAr: 'كور', one: 'Training Football', oneAr: 'كورة تدريب', price: 320,
        photos: {
          White: '1660926655155-8b1f8f9079f5',
          Blue: '1614632537190-23e4146777db',
          Black: '1766934824981-e42683c907bd',
          Multicolor: '1551958219-acbc608c6377',
        } },
      { code: 'BLK', name: 'Toys', nameAr: 'ألعاب', one: 'Building Blocks Set', oneAr: 'طقم مكعبات', price: 430,
        photos: {
          Multicolor: '1575364289437-fb1479d52732',
          Beige: '1730382625230-3756013c515c',
          Red: '1638802538115-041e14d28d6a',
          Brown: '1589495374906-b7f5ca5de879',
        } },
    ],
  },
];
