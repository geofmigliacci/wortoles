# Changelog
<a name="0.4.0"></a>
## [0.4.0](https://www.github.com/geofmigliacci/wortoles/releases/tag/v0.4.0) (2027-01-01)

### Features

* **inventory:** add the wands and mage books of the QoLLU mod ([fb42789](https://www.github.com/geofmigliacci/wortoles/commit/fb42789046044c5f167da8f11f70ed8d758ed671))

### Bug Fixes

* read the English texts of mods with a bare & in them ([af8ae43](https://www.github.com/geofmigliacci/wortoles/commit/af8ae43f26d3c1bef82bafd91bdb6a9253a80bcd))
* show an unknown entity in the English texts as the game does ([5c3506b](https://www.github.com/geofmigliacci/wortoles/commit/5c3506b657c34c647361f512ea7308f7f11f752f))
* warn and log when the game's English texts cannot be read ([dbf9cff](https://www.github.com/geofmigliacci/wortoles/commit/dbf9cffbf0a07fc149d60924d3ffca85ed391205))
* **party:** add fighters to a save that never held a lycanthrope ([9daaf88](https://www.github.com/geofmigliacci/wortoles/commit/9daaf88aef2f0e6b64ee39e521c87dd352f58956))

### Performance

* read the game's pictures outside the lock ([8056d22](https://www.github.com/geofmigliacci/wortoles/commit/8056d2211359f08f3196b922c96238152c8fd295))

### Refactoring

* split the game data loading into typed classes ([afecf02](https://www.github.com/geofmigliacci/wortoles/commit/afecf02929cd5e3a8153e9f07fc7f2b57d824247))
* **party:** split the traits, lycanthropy and creation out of Unit ([ca6f40c](https://www.github.com/geofmigliacci/wortoles/commit/ca6f40c6881f9a2ca6088a66426a1bcf04b1cbad))

<a name="0.3.1"></a>
## [0.3.1](https://www.github.com/geofmigliacci/wortoles/releases/tag/v0.3.1) (2026-12-30)

### Bug Fixes

* **format:** skip the joints of a split skin to the right byte ([ea1ad0c](https://www.github.com/geofmigliacci/wortoles/commit/ea1ad0cc501bf6ca9c6af782d0206e2e68b5631c))
* **infra:** open saves when the game data repeats an id ([c7ccaf3](https://www.github.com/geofmigliacci/wortoles/commit/c7ccaf393b7b4d605ef2b32a9241c61a92326cf2))
* **party:** add a trait to a fighter whose first trait belongs to another unit ([c6112fb](https://www.github.com/geofmigliacci/wortoles/commit/c6112fb3d44a9e0a29edc671bb43399f9d8aba7d))
* **party:** save when a fighter's profession is not among its traits ([c2eab16](https://www.github.com/geofmigliacci/wortoles/commit/c2eab165124176e50390bdd0b55a7f534ffcd1b3))
* **tools:** drop the backups newer saves keep inside when anonymising ([1a756ce](https://www.github.com/geofmigliacci/wortoles/commit/1a756ceba0724f95f8b98da770f8921d5f8290e5))

<a name="0.3.0"></a>
## [0.3.0](https://www.github.com/geofmigliacci/wortoles/releases/tag/v0.3.0) (2026-12-28)

### Features

* **party:** edit a fighter's appearance, with a 3D preview ([1745dc7](https://www.github.com/geofmigliacci/wortoles/commit/1745dc7de3202feed88ad59029ddbd0ce5346446))
* **party:** edit the appearance of horses and ponies ([49a2160](https://www.github.com/geofmigliacci/wortoles/commit/49a216077bef0f0d21a3f0f089c762a9ea3d0429))
* **party:** rename fighters with the game's own rules ([a4aae6c](https://www.github.com/geofmigliacci/wortoles/commit/a4aae6c2d93723e1e51e9394fa2c87dce3363e4a))
* **party:** show portraits in the fighter list ([ee66edb](https://www.github.com/geofmigliacci/wortoles/commit/ee66edb341beff3e206a1a7de6bcf5b41b1568fb))
* **party:** show the Appearance tab right after Fighter ([2c5c180](https://www.github.com/geofmigliacci/wortoles/commit/2c5c180bd2a18cf9839340fe4845b6220c5fc3e8))

### Bug Fixes

* **party:** free the graphics memory of portraits already drawn ([877cf98](https://www.github.com/geofmigliacci/wortoles/commit/877cf98d24035a09066d475c483587b98a82b017))
* **party:** stop a fighter's number boxes at the last choice ([07756e5](https://www.github.com/geofmigliacci/wortoles/commit/07756e5273acfaef5373e1ffcce07c2a820f649f))
* **party:** stop the flicker when a save is written ([9560c3a](https://www.github.com/geofmigliacci/wortoles/commit/9560c3a08c6036c1f107481d43429813c4ada355))

### Performance

* give unused memory back sooner ([ff887ee](https://www.github.com/geofmigliacci/wortoles/commit/ff887eea5be242ba3818125d51872120a74eb751))

### Refactoring

* draw a fighter's head from the game's models ([c2c69ef](https://www.github.com/geofmigliacci/wortoles/commit/c2c69efa83fa62a07b0c32cba697c55bd928f906))
* rename Heads to Portraits ([0d54a73](https://www.github.com/geofmigliacci/wortoles/commit/0d54a73db0350f01fd62d1c038c5372f420ef33d))
* **format:** add a reader for the game's 3D models and textures ([120b64b](https://www.github.com/geofmigliacci/wortoles/commit/120b64ba876c1e60fa4e5cc28dcc19b72fe17929))
* **party:** read and write a fighter's look ([0d6b430](https://www.github.com/geofmigliacci/wortoles/commit/0d6b430ae561088304398350e72b23749c9bdbf3))

<a name="0.2.0"></a>
## [0.2.0](https://www.github.com/geofmigliacci/wortoles/releases/tag/v0.2.0) (2026-12-21)

### Features

* add a fighter or an animal to the party ([139c194](https://www.github.com/geofmigliacci/wortoles/commit/139c194a3bae7b64ee7ca8d263f464d13709be1b))
* add keyboard shortcuts for the pages, the search and Remove ([aed1e18](https://www.github.com/geofmigliacci/wortoles/commit/aed1e188d2523ae81bdfe56302c53ca1e95646e2))
* edit happiness and valour in the wallet ([aaae9f1](https://www.github.com/geofmigliacci/wortoles/commit/aaae9f12a997e9f3317ddae23ece53f759a532ad))
* edit the injection and mutations of lycanthropes ([5137d4d](https://www.github.com/geofmigliacci/wortoles/commit/5137d4df2a209d9c78ea385524e1dc9f60421cff))
* give the cavalier skills their own tab ([e89d8e0](https://www.github.com/geofmigliacci/wortoles/commit/e89d8e05e453c2c3057874367688d9719c1f3d83))
* hide the learned recipes of the Compendium ([d2ce32f](https://www.github.com/geofmigliacci/wortoles/commit/d2ce32f9586cc389458ecb814289c0f682edb84f))
* implement lycanthropy management ([25c5b8e](https://www.github.com/geofmigliacci/wortoles/commit/25c5b8e956bfebdecafb95d9add687cdf6327a08))
* light up the row under the mouse ([dc7eca4](https://www.github.com/geofmigliacci/wortoles/commit/dc7eca4db07929cb57a9dc64af897d193d1cf1b5))
* pick oils and reinforcements in a search dialog ([9e6022f](https://www.github.com/geofmigliacci/wortoles/commit/9e6022f2a68407582d622866cfa6617b0c4dff13))
* remove a fighter from the party ([bec908c](https://www.github.com/geofmigliacci/wortoles/commit/bec908cf71c4c7296e67359a8671c4d7dc05efd1))
* show a picture of the game behind every fighter ([1a7f5fc](https://www.github.com/geofmigliacci/wortoles/commit/1a7f5fce29228b990744c9c1becd6d915672200b))
* show the full item card in the Add item dialog ([fac5ea4](https://www.github.com/geofmigliacci/wortoles/commit/fac5ea4d5cda735bd3de4a91c34dcd4b9c780351))
* show the real stats of weapons and armours ([b3dc632](https://www.github.com/geofmigliacci/wortoles/commit/b3dc632ed49a4d1b029b6c794b71fad0a9975426))
* show the store and the game's own version ([3c95a5b](https://www.github.com/geofmigliacci/wortoles/commit/3c95a5b081e87b6c9c88b9fcd58561770cf3be5d))
* **inventory:** show the effects of oils and reinforcements ([fbd68e1](https://www.github.com/geofmigliacci/wortoles/commit/fbd68e1f0bb5a7127bc2cfe555007580a4835529))
* **inventory:** show the stars of the gear on the chest grid ([20c84d1](https://www.github.com/geofmigliacci/wortoles/commit/20c84d1b620044648f1ba52de7f872dfd2c22276))
* **launcher:** find the game in every PC store, or in a folder the user chooses ([1f7e236](https://www.github.com/geofmigliacci/wortoles/commit/1f7e23678e415e187faafce0161d518d6879c4a0))

### Bug Fixes

* keep the right edge of the last skill tile ([740fe4c](https://www.github.com/geofmigliacci/wortoles/commit/740fe4c9388d9912ec1bda599db81b2d684b4f9e))
* keep the selected chest item after saving ([3e7c8f5](https://www.github.com/geofmigliacci/wortoles/commit/3e7c8f5065dd34a60ff30c7a1faafb14f823ddba))
* offer animal collars in the add-item list ([6f42fe5](https://www.github.com/geofmigliacci/wortoles/commit/6f42fe554c8ca386a0948be612d6d9078ed2f565))
* write the words and numbers missing from game texts ([7c3494b](https://www.github.com/geofmigliacci/wortoles/commit/7c3494b558eeb161e54dd8b16a897e3f6f031bdf))
* **inventory:** offer lances, horse armor and saddle gear in the add-item list ([7dd0999](https://www.github.com/geofmigliacci/wortoles/commit/7dd099998526e76a551a0167c021b97feb49d26f))
* **ui:** make spacing, hierarchy and text styles consistent ([ea47416](https://www.github.com/geofmigliacci/wortoles/commit/ea47416aba2fd4a3554e40ecd96e19be041ea045))
* **ui:** show a centred empty state and one search width in the pickers ([2acbd31](https://www.github.com/geofmigliacci/wortoles/commit/2acbd314549cce7cd7a400d98654e32b74647c74))
* **ui:** use one centred empty state everywhere ([1393ebb](https://www.github.com/geofmigliacci/wortoles/commit/1393ebb94aa733e0bc717fa727e6ba9a7a8adeec))

### Refactoring

* move the restore dialog to a XAML view ([e9f5ec3](https://www.github.com/geofmigliacci/wortoles/commit/e9f5ec3c6386560b32b468c3b224164d62d4a99d))
* name the item type lists and use plain ifs ([0f22d9a](https://www.github.com/geofmigliacci/wortoles/commit/0f22d9a18477edcddeaa9b7bef6c56746dcc6de9))
* **format:** add a reader for HashLink bytecode ([0d1448b](https://www.github.com/geofmigliacci/wortoles/commit/0d1448bdf4a8271709c62409f3a8e9bc0a959b3a))

<a name="0.1.1"></a>
## [0.1.1](https://www.github.com/geofmigliacci/wortoles/releases/tag/v0.1.1) (2026-12-19)

### Bug Fixes

* release the old list rows after a save or a fighter change ([745a2bf](https://www.github.com/geofmigliacci/wortoles/commit/745a2bf30d58321ed1c996dff81de6b76eb3e8e7))

### Performance

* keep only the icons the app shows, at 64 px per cell ([7bf37a8](https://www.github.com/geofmigliacci/wortoles/commit/7bf37a8e18cf8638271d29b27d92d4939c0c2562))

