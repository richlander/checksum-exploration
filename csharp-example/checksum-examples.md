# nuget-checksum/v1 examples

## 1. Project graph

The project graph contains the packages from `obj/project.assets.json` after restoring the [net8.0 console project](Example.csproj). Archive sizes count the bytes downloaded from the nuget.org flat container. Entry counts come from the ZIP central directory.

| Package ID | Version | .nupkg bytes | Entries |
|---|---|---:|---:|
| Newtonsoft.Json | 13.0.3 | 2441966 | 24 |
| System.IO.Pipelines | 9.0.1 | 223531 | 22 |
| System.Text.Encodings.Web | 9.0.1 | 293375 | 26 |
| System.Text.Json | 9.0.1 | 1876612 | 65 |

## 2. Project checksum file

The [format decisions](../README.md#line-order) put `size` first and compare other keys in byte order, so `sha3-512` precedes `sha512` when both appear. A `files.sum` digest covers its header and final LF along with all the intervening bytes.

Each package has three lines, and all three are required. They are the package `size`, the package `sha512` and the `sha512` of its `files.sum`. This client generated `files.sum` for every package from the full archive, which is what restore does for an embedded-signature-style package that it downloads in full. No log exists yet, so nothing validated these values against a log record.

[`packages.sum`](packages.sum)

```text
# nuget-checksum/v1
newtonsoft.json 13.0.3 size:2441966
newtonsoft.json 13.0.3 sha512:99b252bc77d1c5f5f7b51fd4ea7d5653e9961d7b3061cf9207f8643a9c7cc9965eebc84d6467f2989bb4723b1a244915cc232a78f894e8b748ca882a7c89fb92
newtonsoft.json 13.0.3/files.sum sha512:bccda38ffef65814191cfe3d0ab05a67b9f24a4d780cb4c0aa2330c009b41859a855efd44eff5f7037bec642a30bafb5ed7d18aaaea97c3a0aaef773480e922c
system.io.pipelines 9.0.1 size:223531
system.io.pipelines 9.0.1 sha512:59f0fcd3a5f9b80d249b07b2669ff2774bad1c34e630fcbd7723599325c73204a6e2ed449aa3cd18f015c63dc342a086c2b4970792bda9c2e4a0d202e24924fc
system.io.pipelines 9.0.1/files.sum sha512:dc7d5051608f13566e17426b176a8beae3749ce07dc914be6880823a5b6c7cd5fef2a8b665760d0d395cbc541197557c2daee5d2166b67125242222c4f19a4a4
system.text.encodings.web 9.0.1 size:293375
system.text.encodings.web 9.0.1 sha512:7f72944ebec565fc9e0624e610e919a2e6fd75af467cbb11fa8237aacb13f5f835cabede762823b5634f88764987c7171a193dd9113e34180d659f6aef3dcad4
system.text.encodings.web 9.0.1/files.sum sha512:42639b7c675e6bd1e7c32c93beae2953ffd7c16d17a081b540d96b3699212497f598d93a4392b85a6b36d247ab0f1a59fee812071b376b770e1a2c642801db77
system.text.json 9.0.1 size:1876612
system.text.json 9.0.1 sha512:8c4707c5f64f3a34e14faa0f8a2ec3cb10b4d785f8fe3aefdcb3eb1d89d5cf7905f58bbd1f56a5c0fc24ffdc355d66505b2cef88c3a8b20b2ea8585f7f92d16c
system.text.json 9.0.1/files.sum sha512:ac661844c55d28a694a070b68c2dc21edf654a3327b531cd4e01d51bfb9437a77a59e4893f9e8cf2d94bb1cb08502da6043dd8857a63ecaff0a661e7cbd094ee
```

## 3. Direct references

Newtonsoft.Json and System.Text.Json are embedded-signature-style packages. Neither archive contains `dependencies.sum` or `files.sum`. Each `dependencies.sum` below is a reconstruction using all currently published lower bounds, computed here from the nuspec. Each `files.sum` is the detached list that the registry computes for an existing package, computed here from the published archive. The [local repacks](../repacked/REPORT.md) demonstrate the in-package form with different archive bytes. See the [two forms of `files.sum`](../README.md#two-forms-of-filessum).

Each dependency file has one entry for each dependency across all nuspec groups, including frameworks outside the project graph. A bare version is an inclusive lower bound, and every dependency in these two nuspecs has one. Repeated ID and version pairs appear once. The XML excerpts preserve the original indentation and use LF line endings.

### System.Text.Json 9.0.1

#### Nuspec dependency groups

```xml
    <dependencies>
      <group targetFramework=".NETFramework4.6.2">
        <dependency id="Microsoft.Bcl.AsyncInterfaces" version="9.0.1" exclude="Build,Analyzers" />
        <dependency id="System.IO.Pipelines" version="9.0.1" exclude="Build,Analyzers" />
        <dependency id="System.Text.Encodings.Web" version="9.0.1" exclude="Build,Analyzers" />
        <dependency id="System.Buffers" version="4.5.1" exclude="Build,Analyzers" />
        <dependency id="System.Memory" version="4.5.5" exclude="Build,Analyzers" />
        <dependency id="System.Runtime.CompilerServices.Unsafe" version="6.0.0" exclude="Build,Analyzers" />
        <dependency id="System.Threading.Tasks.Extensions" version="4.5.4" exclude="Build,Analyzers" />
        <dependency id="System.ValueTuple" version="4.5.0" exclude="Build,Analyzers" />
      </group>
      <group targetFramework="net8.0">
        <dependency id="System.IO.Pipelines" version="9.0.1" exclude="Build,Analyzers" />
        <dependency id="System.Text.Encodings.Web" version="9.0.1" exclude="Build,Analyzers" />
      </group>
      <group targetFramework="net9.0" />
      <group targetFramework=".NETStandard2.0">
        <dependency id="Microsoft.Bcl.AsyncInterfaces" version="9.0.1" exclude="Build,Analyzers" />
        <dependency id="System.IO.Pipelines" version="9.0.1" exclude="Build,Analyzers" />
        <dependency id="System.Text.Encodings.Web" version="9.0.1" exclude="Build,Analyzers" />
        <dependency id="System.Buffers" version="4.5.1" exclude="Build,Analyzers" />
        <dependency id="System.Memory" version="4.5.5" exclude="Build,Analyzers" />
        <dependency id="System.Runtime.CompilerServices.Unsafe" version="6.0.0" exclude="Build,Analyzers" />
        <dependency id="System.Threading.Tasks.Extensions" version="4.5.4" exclude="Build,Analyzers" />
      </group>
    </dependencies>
```

#### Dependency file

`pack` leaves a dependency out when it cannot find a digest for it in `packages.sum` or the log, which is the usual case for a package built in the same release. Every dependency of System.Text.Json 9.0.1 is published now, so this file lists all 8 dependencies from the nuspec. Microsoft.Bcl.AsyncInterfaces 9.0.1, System.IO.Pipelines 9.0.1 and System.Text.Encodings.Web 9.0.1 name the same repository commit in their nuspecs as System.Text.Json 9.0.1 (`c8acea22626efab11c13778c028975acdc34678f`). A common commit suggests a shared release. It cannot tell us whether the digests were available when the package was built.

[`packages/system.text.json/9.0.1/dependencies.sum`](packages/system.text.json/9.0.1/dependencies.sum)

```text
# nuget-checksum/v1
microsoft.bcl.asyncinterfaces 9.0.1 size:98018
microsoft.bcl.asyncinterfaces 9.0.1 sha3-512:ccf11e09087122d6b2a56a17cd87f47e448904545998c664211a57fc779628d1d957f018e8e1f48852b527db20668100e413fb0600b6132aa003665b38565eda
microsoft.bcl.asyncinterfaces 9.0.1 sha512:ebdf55cad3cb46328b291013cbbadd23e56d1c07374b47fbb0fdf886ff41395bc058b52d5f2908a15346a75fb7de2d604ed2a480143aac3b31b03b58ecd6d851
microsoft.bcl.asyncinterfaces 9.0.1/files.sum sha3-512:b3c058ed04b77b9ee21d15f34230025e02254579f531718dc50cf05fe94aa4f11775a27332b9262f68a76a99fbe9463501367219f50153fedb7a52b529915323
microsoft.bcl.asyncinterfaces 9.0.1/files.sum sha512:547925fcebf20837ce99e422b5a77a48a8bdedd610ad71f1acfde604c3b38708a7c25191c8f821963793c091a80f17d953471804b19b180657da1f5cb8294978
system.buffers 4.5.1 size:93737
system.buffers 4.5.1 sha3-512:f0ea9d9e929f0b5fa00919f4d548cd0b9ec4bc8ec241b8a7f621058d61d5ca90bad66088327b81197fd1a4c84480996aab84731428af0b38a85077eb0c3e54b0
system.buffers 4.5.1 sha512:80da6158e55b9bcf7e0b5e6379b9cf45a632914f037b53c5bf5609576e3cd7821f7861956b73d74470d2d0c2e56dd235a5ef4ca6ffe7e192b820dc2d023aaff2
system.buffers 4.5.1/files.sum sha3-512:592318ae151f7dad52a12b7851dcdd1bc40aea5ab8b60fe68ac81ec31d10c2d0e2da1e1d0143cb373ce13e13c5560c76a4647d38f57ba6e3c6762903c5a420bd
system.buffers 4.5.1/files.sum sha512:c223c29442c7ceae2f31355c71e4021d2223fe19cdce207f4d313047be0887a37ea3e6cf11d6b1076e2f8dd35e4a9c291743370c1c975a876831d817a4aa9e53
system.io.pipelines 9.0.1 size:223531
system.io.pipelines 9.0.1 sha3-512:113fc03d277595ce5140bdd0a5daf430902b6894db86f80f1954560262be9d17965e067a08c4553779f4864ed7ff5ad532b3a7888b3611b55dd1680c980ac452
system.io.pipelines 9.0.1 sha512:59f0fcd3a5f9b80d249b07b2669ff2774bad1c34e630fcbd7723599325c73204a6e2ed449aa3cd18f015c63dc342a086c2b4970792bda9c2e4a0d202e24924fc
system.io.pipelines 9.0.1/files.sum sha3-512:e677f4a2ed2eeaf5e2a1b060614b06d8291a18bf78860471afee8c0e9fc8d36b96bf869d504d4e8c36e25f1cc590ee2b562a84e0dc2b046f007b330920ba6f19
system.io.pipelines 9.0.1/files.sum sha512:dc7d5051608f13566e17426b176a8beae3749ce07dc914be6880823a5b6c7cd5fef2a8b665760d0d395cbc541197557c2daee5d2166b67125242222c4f19a4a4
system.memory 4.5.5 size:208978
system.memory 4.5.5 sha3-512:ecfbd96d117e55a9f918bcc2b2e95cab8a60d703f6ba3738ed58111147b91d9e65769b2949ecbdfd7eac6ea1d523ad82789baef1d892d371b22f7d0e29268ed1
system.memory 4.5.5 sha512:e8c8e536c97b94ac3443c940b30dad43cf6e97dc7a8c3d989371048fe74e168606384f5e0143bdc0d86f7783bf9fdee8417964cb3a8a5d752713e90b125172dc
system.memory 4.5.5/files.sum sha3-512:420cbe19459e3529477465b9c7bb473586d045707989067af74e854a606c71d172d85b866ee45c5984c862fc775d5ba6982ebb893b045de4a3b3f9d78b46b323
system.memory 4.5.5/files.sum sha512:c2acd3784985b9023de5a073b063548d3e43b3052dddc458d9fd46e84b66e5cd7da0d4cc0551590a12f598ad0727f2b9b4b2869e729d144c3fb44caca2de9d7d
system.runtime.compilerservices.unsafe 6.0.0 size:84343
system.runtime.compilerservices.unsafe 6.0.0 sha3-512:a893ac4780c02528df27705d61c94c617088a72204befdaa3b8022a5436e46c9e9518610f7040114a468fce8b5d27369ceece3bd6141302dbf14ee596579ea64
system.runtime.compilerservices.unsafe 6.0.0 sha512:d4057301be4ec4936f24b9ce003b5ec4d99681ab6d9b65d5393dd38d04cdec37784aaa12c1a8b50ac3767ed878dae425749490773fec01e734f93cf1045822b3
system.runtime.compilerservices.unsafe 6.0.0/files.sum sha3-512:93cd4f866c77573eb490c562d12f32f4fbb93414ad753d327066a05aa0e0407b77812e922a741867538b54d8d49d58d3dd5ce51cabdc457f0d2e67d0dc596171
system.runtime.compilerservices.unsafe 6.0.0/files.sum sha512:2b7f0e1ae852793cde389e4f1f4f6658a012c8bd137023ffc40e60c18c906988209689c58d01f3b8c17c29ffdd748ef15fba30cf664b501362dfeccd6c669553
system.text.encodings.web 9.0.1 size:293375
system.text.encodings.web 9.0.1 sha3-512:970c2b542300b5e77cfc58f5c077fbf7362d8157c4f8c7cb5d577ac83e66fd8dd6730af92b4b436a5c5fa74949965a45c7a4d2d4551551ad201c71772af92ac2
system.text.encodings.web 9.0.1 sha512:7f72944ebec565fc9e0624e610e919a2e6fd75af467cbb11fa8237aacb13f5f835cabede762823b5634f88764987c7171a193dd9113e34180d659f6aef3dcad4
system.text.encodings.web 9.0.1/files.sum sha3-512:90a869e1834f91ea48fb36cce96b28a026a8552616eb95b3c47c06fcb5d15229bb74bde7f258cb089e9cf26c91958912bfdbbc4e597278e2e5f673eb7be9e5f7
system.text.encodings.web 9.0.1/files.sum sha512:42639b7c675e6bd1e7c32c93beae2953ffd7c16d17a081b540d96b3699212497f598d93a4392b85a6b36d247ab0f1a59fee812071b376b770e1a2c642801db77
system.threading.tasks.extensions 4.5.4 size:89582
system.threading.tasks.extensions 4.5.4 sha3-512:73f7df204769267ab41624efe32b054698640b4254c849dee7d3f822eae44c1b164c0928baaa42356b3ce28c5d8ebf5d8bedace77bfc9f0aed74da7e08c04dcd
system.threading.tasks.extensions 4.5.4 sha512:68052086e77d3c7198737a3da163d67740b7c44f93250c39659b3bf21b6547a9abf64cbf40481f5c78f24361af3aaf47d52d188b371554a0928a7f7665c1fc14
system.threading.tasks.extensions 4.5.4/files.sum sha3-512:544b9732b7c283a1ce2edbb6822e1ddb1727683e8134773e26747dd688dad9f369f86869760ef8329fca5b7e150f429a317e1f27a278b6245341fd3cd5717e9d
system.threading.tasks.extensions 4.5.4/files.sum sha512:90f974984d5c87d4770a8d3e5a71189dae700ce649228c45b47d395a0b481346ce92ef11392f8857f151be0e3071bf912de58e5945a2d410f4310482ff166799
system.valuetuple 4.5.0 size:204904
system.valuetuple 4.5.0 sha3-512:e01034abc1d44d06ccfd687fd69f1ef1ceb153cfb30873a5ec14f2d64ba6f60115583b626c70d7007277bf228a524d02965bf5bda74f7ac97591bc26673c2412
system.valuetuple 4.5.0 sha512:fa00ebb5045d12c51274f64411c551981beceb1266a8606a4731063109b95ea1f15939197bf3d2ba899db61e593dc39bfce876908bba34286823525093ae3d8e
system.valuetuple 4.5.0/files.sum sha3-512:b1825bcf135ea6fcbd47bf316c5e62766c60ec09f142a1c5925e8989ad84ec49e82557701c1f0b78146df3e9e080407d31636f666282d8209d5b13eb06e5aff1
system.valuetuple 4.5.0/files.sum sha512:012e21740a891fe33a865f0845b550fad2b115253a64f66cde6d3947c1a00a3b08e8a45e102c68f20e0d572c02167b1d43ad73ddfeb309abc627f0de259b7b4c
```

#### Detached files.sum for System.Text.Json 9.0.1

[`packages/system.text.json/9.0.1/files.sum`](packages/system.text.json/9.0.1/files.sum)

```text
# nuget-checksum/v1
system.text.json 9.0.1/.signature.p7s size:25616
system.text.json 9.0.1/.signature.p7s sha3-512:637ab8361bcced0446a4aea038f2510e1710ac093db374278f71c2e823ae0b61fe39edb8a6966bde151e66fd26a2c3c9f64856064abeec3ff1608ac7ae23316d
system.text.json 9.0.1/.signature.p7s sha512:d9f76e4ba47f465d38f5e91dbebf198288e4c5a72f3913f4d7e4889ae65616b0dafc88fe1f7b50fa6c0c0fe939666bf47e4e05f29326dbb368a273e7ecbc6b21
system.text.json 9.0.1/Icon.png size:2140
system.text.json 9.0.1/Icon.png sha3-512:6258b64dec42b256d850e9cee06c9a30b79aaab88ce716cf3e1ca504ecadca30ec85bd6c3577122aef7ae3dd12cadf047fadba4bf20f20d90ff6d6488834caa8
system.text.json 9.0.1/Icon.png sha512:6f4243cc295442eaca7a9358b8eaebfb9dd75a95d67ed25fbb4fa82315ac8e1496fa6a7df59fe7c3eea7be0341c48c3e5ffd76a8c9f4fcb9e2d433d32cac1158
system.text.json 9.0.1/LICENSE.TXT size:1139
system.text.json 9.0.1/LICENSE.TXT sha3-512:9bc18fb4b3773440ca682e3677942b237d06c2701764bb70066f111f265b3238f2c1d86107c3f2ee228249aa1389f2984573fefc6d8a43b88768f2b21831754e
system.text.json 9.0.1/LICENSE.TXT sha512:430f0a57ff6be9cb03316eb7312b70f5a2eb44175edacac242a9fd329257ae52c03de8add8a957cd3a336f99fd638eb89d8d3d1338525d5be21d8f4e22f86f97
system.text.json 9.0.1/PACKAGE.md size:8582
system.text.json 9.0.1/PACKAGE.md sha3-512:b23322ede82ce14df62da1fe42344560628fcfe046cd380d82321d34ef8ecd3d1ea309eb790b0c4b3fd12c41ab6eaa3b4f09e9afef93a41dd36b6cfc8847803a
system.text.json 9.0.1/PACKAGE.md sha512:d86a4cac9302a9f03cf6f7ca16c1f31d22347f20292ae0ee294e9f2b0fa387c4c50c910375ce670162cb603ebfe5e02814e94c8e5aa9b8be25ebae603d211bc0
system.text.json 9.0.1/System.Text.Json.nuspec size:3288
system.text.json 9.0.1/System.Text.Json.nuspec sha3-512:d12ac175b9b8380255e4c2fc9d920c977d2121b7972fdebb67cb02f49db27e6f962750e57a7e952ca11238be0006ce6ddc5eb98b4cdd15ddd6ea364b30c0aec4
system.text.json 9.0.1/System.Text.Json.nuspec sha512:c3179ce96b525081c16f3a2dec6f1f0915ca5729388a32b0c9b20a8448e1eb8663dee527d6d28b019001b0a2e5bb2d1e3513162a5d0fb54de9873aa4d93f7c68
system.text.json 9.0.1/THIRD-PARTY-NOTICES.TXT size:75640
system.text.json 9.0.1/THIRD-PARTY-NOTICES.TXT sha3-512:c7e327aa1f8bad3bdad8efef3b714785a0239267867850335f2f0a128baff8e32f2f3a34626b4809167e914b8851fc1bbd57f1b23b9e87714f6d2911c5f81d7d
system.text.json 9.0.1/THIRD-PARTY-NOTICES.TXT sha512:b72235220124c1f70419ddccc3c961b73cfb59a11c927bd8e0190400c6b42b793da52018ed00ed8f0b0e682637dbb4b987988862dcadd069831e2c62b8bbea2e
system.text.json 9.0.1/[Content_Types].xml size:783
system.text.json 9.0.1/[Content_Types].xml sha3-512:86431387b3987f8e8b8961fa091a3f5ecdf67a181ad950d94b5c3d8a482a37d30214c58d908700e0c49ef877349c490dd3317eac03f9c091ca3f1091a734ba23
system.text.json 9.0.1/[Content_Types].xml sha512:7a07dfda35d457587e4ff113009139800f9e6f7c03914c0e16aa9077e5780a61dd5e813cfce06446663064dec17aea98ebba582a36831b0f0212a2a9f504622b
system.text.json 9.0.1/_rels/.rels size:510
system.text.json 9.0.1/_rels/.rels sha3-512:21ec5f70da12a3292ab1046f5f28c8935ff384740935f150ff0b7d8f1fbc68126374141597426fbfed0069e6d177664bd747ddd1c08ad550ac3351a6bed763a1
system.text.json 9.0.1/_rels/.rels sha512:f90ae4e7025481ea7abfd5b29ca78f33424b9fa313ecb992706f5f96060c318a9c5f2ac3c42ed3d406a4fb42ea51b853876c6949439dc71cdbc5979a40f91284
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/System.Text.Json.SourceGeneration.dll size:197416
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/System.Text.Json.SourceGeneration.dll sha3-512:2ba671e928bfe77d1cc44406989abd96b4541d9ad5fb6012c47d50c9ac81f20ef901947457d5c75a4f5f1c741955bddecbf913c38272b89893af8ad1e516690b
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/System.Text.Json.SourceGeneration.dll sha512:5a3fbaef5f77bf212eaf0122aa24b23c7efcb507c878812bd757eea1a5e69a0357f8ff1c00e95a146c63aca0a6c96220cfe68f23509bbd7c2c2cc7ba7ee68b37
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/cs/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/cs/System.Text.Json.SourceGeneration.resources.dll sha3-512:310d49253518177912b947bb4dd193380bce2bc311e3dacdc4c0a9b4d4a697bde340b49735f7fd2ec0cd2c47ab34dfcd4fd68714b7732c14ad524c789a07088f
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/cs/System.Text.Json.SourceGeneration.resources.dll sha512:70618167256794078b75edd7b0c4b474cf9612e71340c4bceec769c0a52502f876265feb46a8a8e18403da9407c0448fdbaa91dc7582bc34ddec9aeccfb93e7c
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/de/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/de/System.Text.Json.SourceGeneration.resources.dll sha3-512:7a0ce5e4fa7ea12f5daf028dc86652f4791148de50a7b4cb26aca43ef8138f0b42598b9a7fbee0e35bdfc38dd531cc0b097e0a1894ed42880eeae4f87ff87b5d
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/de/System.Text.Json.SourceGeneration.resources.dll sha512:49aabed952173a13fd740142f49791ba59185e861ba1c456f66f4adfc339de1e92c6f35c051082cba153d84fb13086136c34a2736eca6c6f4d6d1f89960d2d66
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/es/System.Text.Json.SourceGeneration.resources.dll size:21816
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/es/System.Text.Json.SourceGeneration.resources.dll sha3-512:e69c37fd4d1200f0f993533104af47e22a9e96ef8a31f051ca2994ac3a345377756cb52ba390ff51cba7793dd328d30c9e90cb50139e11a3c70d85ca9d5b2175
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/es/System.Text.Json.SourceGeneration.resources.dll sha512:d6a70f3a1c086d92f306b29707f80a151783919783ac53606e27d8a73a69bf568023fcc59be32d74533e270f7081a9b3c1eeda4f03f3fbe007d06e665fe34606
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/fr/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/fr/System.Text.Json.SourceGeneration.resources.dll sha3-512:9d6474563ed537f9fced8f5588890bbcebc112abeb446c06e13da90bbfef04732ec74630c5a2e7d2e91f0e1dcc5c630f09f679ec05e44dfc2661e8dcf23ef3a5
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/fr/System.Text.Json.SourceGeneration.resources.dll sha512:ea51062dc8a33cbc73d41f034bb4f80a80ac4ac4f2a56b05a0f817b9ed39a63b92a2835285306a4768ffd9927bf885a7a50f3ea611c8245cf273d166f355b63d
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/it/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/it/System.Text.Json.SourceGeneration.resources.dll sha3-512:7e4c9c6221a6801f7dc557fa3ec0539d205000d64f0c9c0ad1867d4aa2a70616837295f7467e2675f14bd2ebe7a2a8f63625d251321e1f413e1772e72861204b
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/it/System.Text.Json.SourceGeneration.resources.dll sha512:103d895cebfa571a1fa46fb0fd0970fe9c4cfb6f3575b1f3ccd9ab5cd946c6a5b11e88c5db958f2d9da38b35f6d7e91fccbf6568bff7f52702166b5db2a6ff26
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/ja/System.Text.Json.SourceGeneration.resources.dll size:22824
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/ja/System.Text.Json.SourceGeneration.resources.dll sha3-512:606566508921301bbba69cdea4b5482271d2d14fbb4ed53db522cc61c641fcfbe8ec0fca4fdd89e0673cde8df944a7d09f652f7ede4e4d7b3168d0c9c61f57fe
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/ja/System.Text.Json.SourceGeneration.resources.dll sha512:12bcb2c10deb180bb6d760cb6ee7124e0e2661e425427588b55e4d3700d08d51e020497885e5631052d11214f13130458972b857651a1d3586a3da8e3d21ccca
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/ko/System.Text.Json.SourceGeneration.resources.dll size:22312
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/ko/System.Text.Json.SourceGeneration.resources.dll sha3-512:0056ccdcb30aab2e429db5d588ec5567131ee72340cd9d5b176af1239400ea81e90ac3ba49d6cc1af54b4b986bc3ed66be878d79ffb100d0a2c5112c97a3f64c
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/ko/System.Text.Json.SourceGeneration.resources.dll sha512:b667877d34ef8436ffb197253888ebd9971f2360f6fea83f6550cfd2ad6890284c92f5f084167accd8ea3a0cb902d27dc575c46169c786086e78c4bc174ee2df
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/pl/System.Text.Json.SourceGeneration.resources.dll size:22312
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/pl/System.Text.Json.SourceGeneration.resources.dll sha3-512:275a4fb3921d12c115820163825f95a246f6d128257a95626979a0a4ef83642314baa9b5f20e12f93e80f7a4c279005fc6ffd584ef52952b680d5b8a378591b3
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/pl/System.Text.Json.SourceGeneration.resources.dll sha512:82c0c30c02e3cd7bd509f6a964d16ebad06a6953bd07a5ea7bde545a20a2f48902cd8faa8dd73316905e48c54d3c591e8993908d824d9aa1e094d26a7855fc3b
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/pt-BR/System.Text.Json.SourceGeneration.resources.dll size:21816
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/pt-BR/System.Text.Json.SourceGeneration.resources.dll sha3-512:5fc1eda777edeb89d2acaee3e87ea3b8257098d4fa3a46c9f9313e1d1bca9500ddab1839c567b84a96a34b1849edd8a92f9e37f44464db44a3927f0285cddec3
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/pt-BR/System.Text.Json.SourceGeneration.resources.dll sha512:d5aa2f6921760b6d29637b310daa2d23bda42f3fa2eea91b4844548d5e445e44f41945c03b8d4d459215c69f6769bd69668db1def6e331685c2dc3cd8cfa0bba
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/ru/System.Text.Json.SourceGeneration.resources.dll size:23840
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/ru/System.Text.Json.SourceGeneration.resources.dll sha3-512:4e9fb878b9a7471ce17025240c50153301ee50a130584cfbcc09008adc5febc5e4b8090393761c679978f7a5e0a5990100d44bb65a74143501c81cd81ae3c1a2
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/ru/System.Text.Json.SourceGeneration.resources.dll sha512:0bb0f8bed306667529ed04b67cdac9de5034700e953b255af334248370c5786d9c52f78a4a8c694b3b7408ae331f82b5f8f384e551089a5a9510581638ce766f
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/tr/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/tr/System.Text.Json.SourceGeneration.resources.dll sha3-512:7eb9fea539ba47fcdf2215ee6390e8c5a6baf33f193592f12dfb440ab5f6b48fdb79c847ca3580aa6115b201fa33a4e88509a17e4387d341c326c6ef3eb8eff5
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/tr/System.Text.Json.SourceGeneration.resources.dll sha512:6229dc8853cdb678034ae630c7a9c7ce32aa9e60ec2686d1c62a62442c9b65c38740bde315c5b382ed00c25a57cbc3209d1ac8a3260054989e6cadb693a20346
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/zh-Hans/System.Text.Json.SourceGeneration.resources.dll size:21296
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/zh-Hans/System.Text.Json.SourceGeneration.resources.dll sha3-512:c14dbded44633254fcbd27bd4b8acfd6e9a8f2467045b7c2ffe5b308d38e1353d2c87d5fa5ab501d3772bf6a0ac6a6533811430c4ad349b60ca5541985ec94be
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/zh-Hans/System.Text.Json.SourceGeneration.resources.dll sha512:51db03b37cf6dc9c8e9bc71e7b8833d48f7cf9dcb8077e6697327c586f89886c1b28670e683cbd98a150e9635f1a84388cb380d9708ffd3fb90f749278302ac2
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/zh-Hant/System.Text.Json.SourceGeneration.resources.dll size:21288
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/zh-Hant/System.Text.Json.SourceGeneration.resources.dll sha3-512:bc088bc8f6fbb7e51bc0b75af1b987343f224ddd7a1254bdbafd8a3e7406f6819c36a4e3f88da1635760206488182f582bef464aa758157e694f59203630b578
system.text.json 9.0.1/analyzers/dotnet/roslyn3.11/cs/zh-Hant/System.Text.Json.SourceGeneration.resources.dll sha512:3d2b2526dd3352ea65922827710d7e1f3526dd836ebf71640c3f3e995120f03a2f8739c170331eff8035d1416a10c332a4ea2e21e01d1ebb5bdb6fd759b22378
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/System.Text.Json.SourceGeneration.dll size:214328
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/System.Text.Json.SourceGeneration.dll sha3-512:e672ef4d4344f10b761b95489e29706859eb43baaf3947f3eac4bc0488b1e45fc6f603d75a0a2a62ae470f95eedd07a914e96748c796159f9224fc9eb658c151
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/System.Text.Json.SourceGeneration.dll sha512:a07d5cc41bbabf1929eb7248a876b7c0e45f0272806fc8a4bbb61dc1b6621d50de0935acd34e83600a86c28fb880d9e09e9915d03e144c53f5ef7925efcd806a
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/cs/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/cs/System.Text.Json.SourceGeneration.resources.dll sha3-512:310d49253518177912b947bb4dd193380bce2bc311e3dacdc4c0a9b4d4a697bde340b49735f7fd2ec0cd2c47ab34dfcd4fd68714b7732c14ad524c789a07088f
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/cs/System.Text.Json.SourceGeneration.resources.dll sha512:70618167256794078b75edd7b0c4b474cf9612e71340c4bceec769c0a52502f876265feb46a8a8e18403da9407c0448fdbaa91dc7582bc34ddec9aeccfb93e7c
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/de/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/de/System.Text.Json.SourceGeneration.resources.dll sha3-512:7a0ce5e4fa7ea12f5daf028dc86652f4791148de50a7b4cb26aca43ef8138f0b42598b9a7fbee0e35bdfc38dd531cc0b097e0a1894ed42880eeae4f87ff87b5d
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/de/System.Text.Json.SourceGeneration.resources.dll sha512:49aabed952173a13fd740142f49791ba59185e861ba1c456f66f4adfc339de1e92c6f35c051082cba153d84fb13086136c34a2736eca6c6f4d6d1f89960d2d66
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/es/System.Text.Json.SourceGeneration.resources.dll size:21816
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/es/System.Text.Json.SourceGeneration.resources.dll sha3-512:e69c37fd4d1200f0f993533104af47e22a9e96ef8a31f051ca2994ac3a345377756cb52ba390ff51cba7793dd328d30c9e90cb50139e11a3c70d85ca9d5b2175
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/es/System.Text.Json.SourceGeneration.resources.dll sha512:d6a70f3a1c086d92f306b29707f80a151783919783ac53606e27d8a73a69bf568023fcc59be32d74533e270f7081a9b3c1eeda4f03f3fbe007d06e665fe34606
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/fr/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/fr/System.Text.Json.SourceGeneration.resources.dll sha3-512:9d6474563ed537f9fced8f5588890bbcebc112abeb446c06e13da90bbfef04732ec74630c5a2e7d2e91f0e1dcc5c630f09f679ec05e44dfc2661e8dcf23ef3a5
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/fr/System.Text.Json.SourceGeneration.resources.dll sha512:ea51062dc8a33cbc73d41f034bb4f80a80ac4ac4f2a56b05a0f817b9ed39a63b92a2835285306a4768ffd9927bf885a7a50f3ea611c8245cf273d166f355b63d
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/it/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/it/System.Text.Json.SourceGeneration.resources.dll sha3-512:7e4c9c6221a6801f7dc557fa3ec0539d205000d64f0c9c0ad1867d4aa2a70616837295f7467e2675f14bd2ebe7a2a8f63625d251321e1f413e1772e72861204b
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/it/System.Text.Json.SourceGeneration.resources.dll sha512:103d895cebfa571a1fa46fb0fd0970fe9c4cfb6f3575b1f3ccd9ab5cd946c6a5b11e88c5db958f2d9da38b35f6d7e91fccbf6568bff7f52702166b5db2a6ff26
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/ja/System.Text.Json.SourceGeneration.resources.dll size:22824
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/ja/System.Text.Json.SourceGeneration.resources.dll sha3-512:606566508921301bbba69cdea4b5482271d2d14fbb4ed53db522cc61c641fcfbe8ec0fca4fdd89e0673cde8df944a7d09f652f7ede4e4d7b3168d0c9c61f57fe
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/ja/System.Text.Json.SourceGeneration.resources.dll sha512:12bcb2c10deb180bb6d760cb6ee7124e0e2661e425427588b55e4d3700d08d51e020497885e5631052d11214f13130458972b857651a1d3586a3da8e3d21ccca
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/ko/System.Text.Json.SourceGeneration.resources.dll size:22312
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/ko/System.Text.Json.SourceGeneration.resources.dll sha3-512:0056ccdcb30aab2e429db5d588ec5567131ee72340cd9d5b176af1239400ea81e90ac3ba49d6cc1af54b4b986bc3ed66be878d79ffb100d0a2c5112c97a3f64c
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/ko/System.Text.Json.SourceGeneration.resources.dll sha512:b667877d34ef8436ffb197253888ebd9971f2360f6fea83f6550cfd2ad6890284c92f5f084167accd8ea3a0cb902d27dc575c46169c786086e78c4bc174ee2df
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/pl/System.Text.Json.SourceGeneration.resources.dll size:22312
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/pl/System.Text.Json.SourceGeneration.resources.dll sha3-512:275a4fb3921d12c115820163825f95a246f6d128257a95626979a0a4ef83642314baa9b5f20e12f93e80f7a4c279005fc6ffd584ef52952b680d5b8a378591b3
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/pl/System.Text.Json.SourceGeneration.resources.dll sha512:82c0c30c02e3cd7bd509f6a964d16ebad06a6953bd07a5ea7bde545a20a2f48902cd8faa8dd73316905e48c54d3c591e8993908d824d9aa1e094d26a7855fc3b
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/pt-BR/System.Text.Json.SourceGeneration.resources.dll size:21816
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/pt-BR/System.Text.Json.SourceGeneration.resources.dll sha3-512:5fc1eda777edeb89d2acaee3e87ea3b8257098d4fa3a46c9f9313e1d1bca9500ddab1839c567b84a96a34b1849edd8a92f9e37f44464db44a3927f0285cddec3
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/pt-BR/System.Text.Json.SourceGeneration.resources.dll sha512:d5aa2f6921760b6d29637b310daa2d23bda42f3fa2eea91b4844548d5e445e44f41945c03b8d4d459215c69f6769bd69668db1def6e331685c2dc3cd8cfa0bba
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/ru/System.Text.Json.SourceGeneration.resources.dll size:23840
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/ru/System.Text.Json.SourceGeneration.resources.dll sha3-512:4e9fb878b9a7471ce17025240c50153301ee50a130584cfbcc09008adc5febc5e4b8090393761c679978f7a5e0a5990100d44bb65a74143501c81cd81ae3c1a2
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/ru/System.Text.Json.SourceGeneration.resources.dll sha512:0bb0f8bed306667529ed04b67cdac9de5034700e953b255af334248370c5786d9c52f78a4a8c694b3b7408ae331f82b5f8f384e551089a5a9510581638ce766f
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/tr/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/tr/System.Text.Json.SourceGeneration.resources.dll sha3-512:7eb9fea539ba47fcdf2215ee6390e8c5a6baf33f193592f12dfb440ab5f6b48fdb79c847ca3580aa6115b201fa33a4e88509a17e4387d341c326c6ef3eb8eff5
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/tr/System.Text.Json.SourceGeneration.resources.dll sha512:6229dc8853cdb678034ae630c7a9c7ce32aa9e60ec2686d1c62a62442c9b65c38740bde315c5b382ed00c25a57cbc3209d1ac8a3260054989e6cadb693a20346
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/zh-Hans/System.Text.Json.SourceGeneration.resources.dll size:21296
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/zh-Hans/System.Text.Json.SourceGeneration.resources.dll sha3-512:c14dbded44633254fcbd27bd4b8acfd6e9a8f2467045b7c2ffe5b308d38e1353d2c87d5fa5ab501d3772bf6a0ac6a6533811430c4ad349b60ca5541985ec94be
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/zh-Hans/System.Text.Json.SourceGeneration.resources.dll sha512:51db03b37cf6dc9c8e9bc71e7b8833d48f7cf9dcb8077e6697327c586f89886c1b28670e683cbd98a150e9635f1a84388cb380d9708ffd3fb90f749278302ac2
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/zh-Hant/System.Text.Json.SourceGeneration.resources.dll size:21288
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/zh-Hant/System.Text.Json.SourceGeneration.resources.dll sha3-512:bc088bc8f6fbb7e51bc0b75af1b987343f224ddd7a1254bdbafd8a3e7406f6819c36a4e3f88da1635760206488182f582bef464aa758157e694f59203630b578
system.text.json 9.0.1/analyzers/dotnet/roslyn4.0/cs/zh-Hant/System.Text.Json.SourceGeneration.resources.dll sha512:3d2b2526dd3352ea65922827710d7e1f3526dd836ebf71640c3f3e995120f03a2f8739c170331eff8035d1416a10c332a4ea2e21e01d1ebb5bdb6fd759b22378
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/System.Text.Json.SourceGeneration.dll size:199464
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/System.Text.Json.SourceGeneration.dll sha3-512:453497b322938f6c7c493fd24dcac478c9e40506206a6a370fc38e30d41d89a2e3c287aaff9a081530109fb5ce8c3866a461aecbe83e3a9aab7833bc945ca5ed
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/System.Text.Json.SourceGeneration.dll sha512:f35a8042c80087670fdf97dbae1a44adea97cca8b43c6f9654f735e0818381a3c71d06b890b61c4753f9dd0aad35877981587eb7f7b56646e5d85bb4e4fea730
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/cs/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/cs/System.Text.Json.SourceGeneration.resources.dll sha3-512:310d49253518177912b947bb4dd193380bce2bc311e3dacdc4c0a9b4d4a697bde340b49735f7fd2ec0cd2c47ab34dfcd4fd68714b7732c14ad524c789a07088f
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/cs/System.Text.Json.SourceGeneration.resources.dll sha512:70618167256794078b75edd7b0c4b474cf9612e71340c4bceec769c0a52502f876265feb46a8a8e18403da9407c0448fdbaa91dc7582bc34ddec9aeccfb93e7c
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/de/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/de/System.Text.Json.SourceGeneration.resources.dll sha3-512:7a0ce5e4fa7ea12f5daf028dc86652f4791148de50a7b4cb26aca43ef8138f0b42598b9a7fbee0e35bdfc38dd531cc0b097e0a1894ed42880eeae4f87ff87b5d
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/de/System.Text.Json.SourceGeneration.resources.dll sha512:49aabed952173a13fd740142f49791ba59185e861ba1c456f66f4adfc339de1e92c6f35c051082cba153d84fb13086136c34a2736eca6c6f4d6d1f89960d2d66
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/es/System.Text.Json.SourceGeneration.resources.dll size:21816
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/es/System.Text.Json.SourceGeneration.resources.dll sha3-512:e69c37fd4d1200f0f993533104af47e22a9e96ef8a31f051ca2994ac3a345377756cb52ba390ff51cba7793dd328d30c9e90cb50139e11a3c70d85ca9d5b2175
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/es/System.Text.Json.SourceGeneration.resources.dll sha512:d6a70f3a1c086d92f306b29707f80a151783919783ac53606e27d8a73a69bf568023fcc59be32d74533e270f7081a9b3c1eeda4f03f3fbe007d06e665fe34606
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/fr/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/fr/System.Text.Json.SourceGeneration.resources.dll sha3-512:9d6474563ed537f9fced8f5588890bbcebc112abeb446c06e13da90bbfef04732ec74630c5a2e7d2e91f0e1dcc5c630f09f679ec05e44dfc2661e8dcf23ef3a5
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/fr/System.Text.Json.SourceGeneration.resources.dll sha512:ea51062dc8a33cbc73d41f034bb4f80a80ac4ac4f2a56b05a0f817b9ed39a63b92a2835285306a4768ffd9927bf885a7a50f3ea611c8245cf273d166f355b63d
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/it/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/it/System.Text.Json.SourceGeneration.resources.dll sha3-512:7e4c9c6221a6801f7dc557fa3ec0539d205000d64f0c9c0ad1867d4aa2a70616837295f7467e2675f14bd2ebe7a2a8f63625d251321e1f413e1772e72861204b
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/it/System.Text.Json.SourceGeneration.resources.dll sha512:103d895cebfa571a1fa46fb0fd0970fe9c4cfb6f3575b1f3ccd9ab5cd946c6a5b11e88c5db958f2d9da38b35f6d7e91fccbf6568bff7f52702166b5db2a6ff26
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/ja/System.Text.Json.SourceGeneration.resources.dll size:22824
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/ja/System.Text.Json.SourceGeneration.resources.dll sha3-512:606566508921301bbba69cdea4b5482271d2d14fbb4ed53db522cc61c641fcfbe8ec0fca4fdd89e0673cde8df944a7d09f652f7ede4e4d7b3168d0c9c61f57fe
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/ja/System.Text.Json.SourceGeneration.resources.dll sha512:12bcb2c10deb180bb6d760cb6ee7124e0e2661e425427588b55e4d3700d08d51e020497885e5631052d11214f13130458972b857651a1d3586a3da8e3d21ccca
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/ko/System.Text.Json.SourceGeneration.resources.dll size:22312
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/ko/System.Text.Json.SourceGeneration.resources.dll sha3-512:0056ccdcb30aab2e429db5d588ec5567131ee72340cd9d5b176af1239400ea81e90ac3ba49d6cc1af54b4b986bc3ed66be878d79ffb100d0a2c5112c97a3f64c
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/ko/System.Text.Json.SourceGeneration.resources.dll sha512:b667877d34ef8436ffb197253888ebd9971f2360f6fea83f6550cfd2ad6890284c92f5f084167accd8ea3a0cb902d27dc575c46169c786086e78c4bc174ee2df
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/pl/System.Text.Json.SourceGeneration.resources.dll size:22312
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/pl/System.Text.Json.SourceGeneration.resources.dll sha3-512:275a4fb3921d12c115820163825f95a246f6d128257a95626979a0a4ef83642314baa9b5f20e12f93e80f7a4c279005fc6ffd584ef52952b680d5b8a378591b3
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/pl/System.Text.Json.SourceGeneration.resources.dll sha512:82c0c30c02e3cd7bd509f6a964d16ebad06a6953bd07a5ea7bde545a20a2f48902cd8faa8dd73316905e48c54d3c591e8993908d824d9aa1e094d26a7855fc3b
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/pt-BR/System.Text.Json.SourceGeneration.resources.dll size:21816
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/pt-BR/System.Text.Json.SourceGeneration.resources.dll sha3-512:5fc1eda777edeb89d2acaee3e87ea3b8257098d4fa3a46c9f9313e1d1bca9500ddab1839c567b84a96a34b1849edd8a92f9e37f44464db44a3927f0285cddec3
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/pt-BR/System.Text.Json.SourceGeneration.resources.dll sha512:d5aa2f6921760b6d29637b310daa2d23bda42f3fa2eea91b4844548d5e445e44f41945c03b8d4d459215c69f6769bd69668db1def6e331685c2dc3cd8cfa0bba
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/ru/System.Text.Json.SourceGeneration.resources.dll size:23840
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/ru/System.Text.Json.SourceGeneration.resources.dll sha3-512:4e9fb878b9a7471ce17025240c50153301ee50a130584cfbcc09008adc5febc5e4b8090393761c679978f7a5e0a5990100d44bb65a74143501c81cd81ae3c1a2
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/ru/System.Text.Json.SourceGeneration.resources.dll sha512:0bb0f8bed306667529ed04b67cdac9de5034700e953b255af334248370c5786d9c52f78a4a8c694b3b7408ae331f82b5f8f384e551089a5a9510581638ce766f
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/tr/System.Text.Json.SourceGeneration.resources.dll size:21800
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/tr/System.Text.Json.SourceGeneration.resources.dll sha3-512:7eb9fea539ba47fcdf2215ee6390e8c5a6baf33f193592f12dfb440ab5f6b48fdb79c847ca3580aa6115b201fa33a4e88509a17e4387d341c326c6ef3eb8eff5
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/tr/System.Text.Json.SourceGeneration.resources.dll sha512:6229dc8853cdb678034ae630c7a9c7ce32aa9e60ec2686d1c62a62442c9b65c38740bde315c5b382ed00c25a57cbc3209d1ac8a3260054989e6cadb693a20346
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/zh-Hans/System.Text.Json.SourceGeneration.resources.dll size:21296
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/zh-Hans/System.Text.Json.SourceGeneration.resources.dll sha3-512:c14dbded44633254fcbd27bd4b8acfd6e9a8f2467045b7c2ffe5b308d38e1353d2c87d5fa5ab501d3772bf6a0ac6a6533811430c4ad349b60ca5541985ec94be
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/zh-Hans/System.Text.Json.SourceGeneration.resources.dll sha512:51db03b37cf6dc9c8e9bc71e7b8833d48f7cf9dcb8077e6697327c586f89886c1b28670e683cbd98a150e9635f1a84388cb380d9708ffd3fb90f749278302ac2
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/zh-Hant/System.Text.Json.SourceGeneration.resources.dll size:21288
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/zh-Hant/System.Text.Json.SourceGeneration.resources.dll sha3-512:bc088bc8f6fbb7e51bc0b75af1b987343f224ddd7a1254bdbafd8a3e7406f6819c36a4e3f88da1635760206488182f582bef464aa758157e694f59203630b578
system.text.json 9.0.1/analyzers/dotnet/roslyn4.4/cs/zh-Hant/System.Text.Json.SourceGeneration.resources.dll sha512:3d2b2526dd3352ea65922827710d7e1f3526dd836ebf71640c3f3e995120f03a2f8739c170331eff8035d1416a10c332a4ea2e21e01d1ebb5bdb6fd759b22378
system.text.json 9.0.1/buildTransitive/net461/System.Text.Json.targets size:622
system.text.json 9.0.1/buildTransitive/net461/System.Text.Json.targets sha3-512:19a657e5f5bc757cec97b3e5fa542d2ee6a990e6026c51591ce3cc3ba6fd82ad432ca217f16f18c4a9b81f1d0f835d28e7ea560aa03167adbcb308c83c99a290
system.text.json 9.0.1/buildTransitive/net461/System.Text.Json.targets sha512:43b412f184c70773e6552d032a87a52e4077e68627b0a531872356f6db54f6142764acdd0bf3f9182371e10eca9cc46574a0a93f956e2be76895f125ab181635
system.text.json 9.0.1/buildTransitive/net462/System.Text.Json.targets size:1245
system.text.json 9.0.1/buildTransitive/net462/System.Text.Json.targets sha3-512:614ca497986241dced74b3adada94255e71f551349cc88aea5b165384b07da201e2b9f76c24f236ba8306a88c3b0036e2eedb8ccedfc3e9438935255c5b1557d
system.text.json 9.0.1/buildTransitive/net462/System.Text.Json.targets sha512:318445e9c8338837e843922a0dd768fe3bb0d8f319b23bd0b2d41de6709f65b6828ef3f4e6e6f9f969db8cbad29c1c90d7140809158072bf7d690c018653e27a
system.text.json 9.0.1/buildTransitive/net8.0/System.Text.Json.targets size:1245
system.text.json 9.0.1/buildTransitive/net8.0/System.Text.Json.targets sha3-512:614ca497986241dced74b3adada94255e71f551349cc88aea5b165384b07da201e2b9f76c24f236ba8306a88c3b0036e2eedb8ccedfc3e9438935255c5b1557d
system.text.json 9.0.1/buildTransitive/net8.0/System.Text.Json.targets sha512:318445e9c8338837e843922a0dd768fe3bb0d8f319b23bd0b2d41de6709f65b6828ef3f4e6e6f9f969db8cbad29c1c90d7140809158072bf7d690c018653e27a
system.text.json 9.0.1/buildTransitive/netcoreapp2.0/System.Text.Json.targets size:622
system.text.json 9.0.1/buildTransitive/netcoreapp2.0/System.Text.Json.targets sha3-512:c2745511a2ce8a5ba01309aac74f25c5ace9c8e8704d7e72c0467a47e7f9c6a27219b4e988893210655d8b080e147f938f80dcd671c85e1ca33162592daa189d
system.text.json 9.0.1/buildTransitive/netcoreapp2.0/System.Text.Json.targets sha512:24dbb8e0b18a9239ed88742cd74d0935b4716d2092bf03c2bbfdfcad16838cdee1f1af467c1ce179bdfc679e2ec1ea0fc4d34fad3d9e3e61762a76dcc3fb94c2
system.text.json 9.0.1/buildTransitive/netstandard2.0/System.Text.Json.targets size:1245
system.text.json 9.0.1/buildTransitive/netstandard2.0/System.Text.Json.targets sha3-512:614ca497986241dced74b3adada94255e71f551349cc88aea5b165384b07da201e2b9f76c24f236ba8306a88c3b0036e2eedb8ccedfc3e9438935255c5b1557d
system.text.json 9.0.1/buildTransitive/netstandard2.0/System.Text.Json.targets sha512:318445e9c8338837e843922a0dd768fe3bb0d8f319b23bd0b2d41de6709f65b6828ef3f4e6e6f9f969db8cbad29c1c90d7140809158072bf7d690c018653e27a
system.text.json 9.0.1/lib/net462/System.Text.Json.dll size:726320
system.text.json 9.0.1/lib/net462/System.Text.Json.dll sha3-512:cb0f9023021b5ae65854846238d537d375308f7b256421047f8530b1d8d405bc11e151fbced7aa1784c12d7c0980652dc805fb1d5eabbb1ba71017440dc4a888
system.text.json 9.0.1/lib/net462/System.Text.Json.dll sha512:06907a73d839c08e85689e285d03bc548938594359c65fd05e9c14223a8470c75703b1dfa6b3d9e3a6ebd845cc26262659f785df0faf5f71bc6ed78626480ca2
system.text.json 9.0.1/lib/net462/System.Text.Json.xml size:570449
system.text.json 9.0.1/lib/net462/System.Text.Json.xml sha3-512:0606bcc077c3e9ac318436fc1ee6b3367333a2947b4e472a21f088b97097b9009e1085ff692ed386caf3e861d7f4d2e386fea2de86cfab219485a324964cd9ae
system.text.json 9.0.1/lib/net462/System.Text.Json.xml sha512:fe5ac871c8224cbb8fee10bcc6b9ab3e3ca8cfaad0bac8ee0e3a0ce7950de916a913dd943c81fb9b1bc6f7deffe5097cce77cd02e1b62b0a003b9d611a50c8ef
system.text.json 9.0.1/lib/net8.0/System.Text.Json.dll size:643376
system.text.json 9.0.1/lib/net8.0/System.Text.Json.dll sha3-512:9d6bc7932e1c546650f2e8fad1e1792616c72e6840e82119593a813c56c861889177e755b0467a4bf8a43fa91b04dba2e6771501af2376fcb2c35a4b134a8fd9
system.text.json 9.0.1/lib/net8.0/System.Text.Json.dll sha512:fda021323572dd4f109298a975e7fbf059370ef2267868cc49c9fc72c790da5438dd620cd56c0d461b10c241720b6d5ca7c95174f90e47e51f72faf70051c6c7
system.text.json 9.0.1/lib/net8.0/System.Text.Json.xml size:570449
system.text.json 9.0.1/lib/net8.0/System.Text.Json.xml sha3-512:0606bcc077c3e9ac318436fc1ee6b3367333a2947b4e472a21f088b97097b9009e1085ff692ed386caf3e861d7f4d2e386fea2de86cfab219485a324964cd9ae
system.text.json 9.0.1/lib/net8.0/System.Text.Json.xml sha512:fe5ac871c8224cbb8fee10bcc6b9ab3e3ca8cfaad0bac8ee0e3a0ce7950de916a913dd943c81fb9b1bc6f7deffe5097cce77cd02e1b62b0a003b9d611a50c8ef
system.text.json 9.0.1/lib/net9.0/System.Text.Json.dll size:617784
system.text.json 9.0.1/lib/net9.0/System.Text.Json.dll sha3-512:86629884dd5f8e8f1cc381d90a510940045383098df19b7e6db8c37023f5d0f906f44fc475a15de35cef5ddc84017b57c0df91da8ac806f93b973815c753bf4e
system.text.json 9.0.1/lib/net9.0/System.Text.Json.dll sha512:b8a86e22284096245877688bb61566ccacb67b5ae9ad98b0e4847226b18e0f8f75508b4b7452a9df92cdc7e908b92da0f56e169c00ecf5062ec57b0c788d2734
system.text.json 9.0.1/lib/net9.0/System.Text.Json.xml size:570449
system.text.json 9.0.1/lib/net9.0/System.Text.Json.xml sha3-512:0606bcc077c3e9ac318436fc1ee6b3367333a2947b4e472a21f088b97097b9009e1085ff692ed386caf3e861d7f4d2e386fea2de86cfab219485a324964cd9ae
system.text.json 9.0.1/lib/net9.0/System.Text.Json.xml sha512:fe5ac871c8224cbb8fee10bcc6b9ab3e3ca8cfaad0bac8ee0e3a0ce7950de916a913dd943c81fb9b1bc6f7deffe5097cce77cd02e1b62b0a003b9d611a50c8ef
system.text.json 9.0.1/lib/netstandard2.0/System.Text.Json.dll size:716600
system.text.json 9.0.1/lib/netstandard2.0/System.Text.Json.dll sha3-512:743edcacbcebe974dfb80d07c710f95bdffa52c70570745bec2a8d3c3dd90dbc9f40056d2e651a917327f7eb98ca340870b555934722cfe4cbcbdba25317bcc2
system.text.json 9.0.1/lib/netstandard2.0/System.Text.Json.dll sha512:6577c90efe556b0031f81812b2dfd5de19b779ffdf7069f1e5dd7bb9b28d7193deb23673a40bfab04497bb2e9e7251998a19e6b4233ba1f84f04e3e314ed5f66
system.text.json 9.0.1/lib/netstandard2.0/System.Text.Json.xml size:570449
system.text.json 9.0.1/lib/netstandard2.0/System.Text.Json.xml sha3-512:0606bcc077c3e9ac318436fc1ee6b3367333a2947b4e472a21f088b97097b9009e1085ff692ed386caf3e861d7f4d2e386fea2de86cfab219485a324964cd9ae
system.text.json 9.0.1/lib/netstandard2.0/System.Text.Json.xml sha512:fe5ac871c8224cbb8fee10bcc6b9ab3e3ca8cfaad0bac8ee0e3a0ce7950de916a913dd943c81fb9b1bc6f7deffe5097cce77cd02e1b62b0a003b9d611a50c8ef
system.text.json 9.0.1/package/services/metadata/core-properties/acd6a948984d479bb74825de181933c7.psmdcp size:1195
system.text.json 9.0.1/package/services/metadata/core-properties/acd6a948984d479bb74825de181933c7.psmdcp sha3-512:092590cd807f031da99ae4f95939219d2dac4b8a14aa3ab09fbaf95d0ff2b16651eaa3130eca97ea92f3126b18ab554dcac942c91646bbcc0404b418ce44a57d
system.text.json 9.0.1/package/services/metadata/core-properties/acd6a948984d479bb74825de181933c7.psmdcp sha512:f268474be50905b68fb919610a916805420a5c051a2b291fcc9f589e87dca3a6a85b78e090e7d307c7c69fdb532afe185f2677efde70fb1821906a8d5bd70538
system.text.json 9.0.1/useSharedDesignerContext.txt size:0
system.text.json 9.0.1/useSharedDesignerContext.txt sha3-512:a69f73cca23a9ac5c8b567dc185a756e97c982164fe25859e0d1dcc1475c80a615b2123af1f5f94c11e3e9402c3ac558f500199d95b6d3e301758586281dcd26
system.text.json 9.0.1/useSharedDesignerContext.txt sha512:cf83e1357eefb8bdf1542850d66d8007d620e4050b5715dc83f4a921d36ce9ce47d0d13c5d85f2b0ff8318d2877eec2f63b931bd47417a81a538327af927da3e
```

### Newtonsoft.Json 13.0.3

#### Nuspec dependency groups

```xml
    <dependencies>
      <group targetFramework=".NETFramework2.0" />
      <group targetFramework=".NETFramework3.5" />
      <group targetFramework=".NETFramework4.0" />
      <group targetFramework=".NETFramework4.5" />
      <group targetFramework=".NETStandard1.0">
        <dependency id="Microsoft.CSharp" version="4.3.0" exclude="Build,Analyzers" />
        <dependency id="NETStandard.Library" version="1.6.1" exclude="Build,Analyzers" />
        <dependency id="System.ComponentModel.TypeConverter" version="4.3.0" exclude="Build,Analyzers" />
        <dependency id="System.Runtime.Serialization.Primitives" version="4.3.0" exclude="Build,Analyzers" />
      </group>
      <group targetFramework=".NETStandard1.3">
        <dependency id="Microsoft.CSharp" version="4.3.0" exclude="Build,Analyzers" />
        <dependency id="NETStandard.Library" version="1.6.1" exclude="Build,Analyzers" />
        <dependency id="System.ComponentModel.TypeConverter" version="4.3.0" exclude="Build,Analyzers" />
        <dependency id="System.Runtime.Serialization.Formatters" version="4.3.0" exclude="Build,Analyzers" />
        <dependency id="System.Runtime.Serialization.Primitives" version="4.3.0" exclude="Build,Analyzers" />
        <dependency id="System.Xml.XmlDocument" version="4.3.0" exclude="Build,Analyzers" />
      </group>
      <group targetFramework="net6.0" />
      <group targetFramework=".NETStandard2.0" />
    </dependencies>
```

#### Dependency file

`pack` leaves a dependency out when it cannot find a digest for it in `packages.sum` or the log, which is the usual case for a package built in the same release. Every dependency of Newtonsoft.Json 13.0.3 is published now, so this file lists all 6 dependencies from the nuspec. None of them names the repository commit in the Newtonsoft.Json 13.0.3 nuspec (`0a2e291c0d9c0c7675d445703e51750363a549ef`), so nothing here points to a dependency from the same release.

[`packages/newtonsoft.json/13.0.3/dependencies.sum`](packages/newtonsoft.json/13.0.3/dependencies.sum)

```text
# nuget-checksum/v1
microsoft.csharp 4.3.0 size:462324
microsoft.csharp 4.3.0 sha3-512:8f3f2204f922b1081563df0c0204822010c7cdb3ed32587b39f3b28c09a497b984155bd68aa22cf2a5050dc5fc3b63ec90a64cf968389b4c8d41a28648826a98
microsoft.csharp 4.3.0 sha512:30c440b34652c8af000557a50286b75579dd5311bf5b9da24e8e572f46a311a747cd46b7e0279607010f34e2c5ee8393041b536366c0770aea8a97c101e2d91a
microsoft.csharp 4.3.0/files.sum sha3-512:e91ffd4c64730680956dd156a4e2eefd23ffbe4b8f0bb52e00b7a25d9a9a0b9278a8812711ff0a6f2b9204bcfc3f12246b4973fa195942d14fa70244339f47a8
microsoft.csharp 4.3.0/files.sum sha512:14d12bb5ac89813143dbb53602d94e5ae7ede0bb9d64fa09d118a308d7d6f57082e799aae9feb7cbeaf7b09e1c83f2b8da88a37ab9a6aa0bb59ccecefcbc79e6
netstandard.library 1.6.1 size:17360
netstandard.library 1.6.1 sha3-512:6e8262214b4f5a3446b1e14188336efa2e325e5afef7c8dacc980cb8e2a67a43648829b7a9f50514d948c6088fe3232a79f7500e712a5dfcfb45ff673bb9f10c
netstandard.library 1.6.1 sha512:0972dc2dbb4925e896f62bce2e59d4e48639320ee38ad3016dcd485fbd6936a0ed08073ad5eef2a612dff05dfc390f3930fff9e79d87a06070eeb8128277cbd0
netstandard.library 1.6.1/files.sum sha3-512:24b5e296623eda8eba9a1673b972dcff1e6e86fe563a83cac43714701ce25321035c943d3553e8f8ddc116c5dc3affcb34d1bdd2dedabc8b32c352eb85b25e5d
netstandard.library 1.6.1/files.sum sha512:9f6b2ec86ac2d1dec44350db56c069107d9c5da8900f16ee9d0510a2c608540feb402034188b47e522856c30e1fbda09d125905703842d42a04d4d83c8e82232
system.componentmodel.typeconverter 4.3.0 size:292985
system.componentmodel.typeconverter 4.3.0 sha3-512:1b5d4e7a2947c4d8275bb6ac68bca43919dd0bcbedf0b5e588c45d41a51650aa85c007d446a91f5287e28770400c228c3ed8ca4ec01325139d5b0a8b94e2d78b
system.componentmodel.typeconverter 4.3.0 sha512:0a2b2f3c25de4a6429c6cb9fbb37409e86168921ea71ec58889912742e39e1b67f5cbe764affc3580aa0ef167c7f73a55332a0abf7b043e89185293029d8b087
system.componentmodel.typeconverter 4.3.0/files.sum sha3-512:08d3f029f71276c10ebe46abfa844b9b6f9c2d51df992c73c52b71935ef40abc49442c929591195200f6e01d6b4cdb97b0d3100fe814ef671772dd7f67bab6eb
system.componentmodel.typeconverter 4.3.0/files.sum sha512:a9ca354f44af8f76f68dd5e4c17030f2569fb4ccf73caeb688030381f8bf787b1bf6fb6e14153ec0fa2f4dc65b88efddb7cf22ba0d12742245e356f716537c7d
system.runtime.serialization.formatters 4.3.0 size:76407
system.runtime.serialization.formatters 4.3.0 sha3-512:66e72e8b45e28bd45a67797484fe50a8c47eabdffe696bcff7c7316deefbfb57d0854fa9ab854b948e4e24b915b38817aa72b72ad9814bde4ef1ab3bda64124d
system.runtime.serialization.formatters 4.3.0 sha512:5b852aca669b8826f5c71b8aaeca490b30875bde55650dc60a6ce90d81ef271554bcf636b22c14e00e6b3eef0445a44f52f41168ede3757f06afea1ee58e0908
system.runtime.serialization.formatters 4.3.0/files.sum sha3-512:86b6c10829693729bf9f07a6edbd98903728ee9c0a70699f063228444472a42afec7662a918718845bfa330a96105abd05e9b4d6c42cc01f96000495e948417e
system.runtime.serialization.formatters 4.3.0/files.sum sha512:aa7d5d69e7749f68881770084de064efadc1ef3471b5921db5a317ef2e41bc6b1a6d826e4029d86622a357df7499bbe40c6bfa3a22b7a9cae288426988cc4c2b
system.runtime.serialization.primitives 4.3.0 size:222471
system.runtime.serialization.primitives 4.3.0 sha3-512:6eea107d2469782d22601cd89a0f77ae3290c4b84450d843abd2c9d78822eab38271ba113df923001dabe0dff5c92e0d4dde5497f219073b25a25b18c5991049
system.runtime.serialization.primitives 4.3.0 sha512:fcf73baadf5675029e91f2e6e4a71c305eece3671ef69f49440f9c6da160d7b33f0a73923d652f2987f7668093f74ed83de72b185de2ce6ec6b37c6e821217ae
system.runtime.serialization.primitives 4.3.0/files.sum sha3-512:808a26990f181c7eb0de2b96c855dae48adc83f6b7c7d40bb06f6e5b5c4c3ac6685c1dcbab99d224bf73cee744ef6dc61b2fa538247b421ba43c0a9dc51b2333
system.runtime.serialization.primitives 4.3.0/files.sum sha512:d4c2c93da01125872a40371a46a95c01429880df14361e5f433d90a969b7352cb12d0d8de7ebaec8748eb7fe1606a9852d4d163ef0ddc80e580eaf039b99f2f7
system.xml.xmldocument 4.3.0 size:285212
system.xml.xmldocument 4.3.0 sha3-512:a69b205fabe0dc5c734b7ee8885c0f59baab6fc4a92ed411499bf67c8cf2d7cff0693767394a391742505577c757a8486dbd5cb7aaa81ded8aede5f64ed4db0f
system.xml.xmldocument 4.3.0 sha512:22251b3f16de9aa06e091b24baea1b8c95752f0d22266faf34e1fb76b347b23f7910cdaf567058e23d06b7079961090ca70805070a2491add5da4d0271afd133
system.xml.xmldocument 4.3.0/files.sum sha3-512:4db4d12bd2fcfa66f2b27941d2e15b0dcde2c78dcad159a57e663165bec299bea054b252f525359f8643b26e5c5154060d29c2b4c9495fb0e15caa5b5929e910
system.xml.xmldocument 4.3.0/files.sum sha512:d793b38e89be7bbe564fc70612cb13eb1bffd10245d5cfdc3e4546f8107a939981816e581cd5413f9b3e291a29aaa7b3a3153d1886576af2907515ed72d773e7
```

#### Detached files.sum for Newtonsoft.Json 13.0.3

[`packages/newtonsoft.json/13.0.3/files.sum`](packages/newtonsoft.json/13.0.3/files.sum)

```text
# nuget-checksum/v1
newtonsoft.json 13.0.3/.signature.p7s size:24497
newtonsoft.json 13.0.3/.signature.p7s sha3-512:ed4e0882b4169567ddf037605bbd782cbf4950ab0a3ecd5853592e2494ead1410c43da03735d898b377e57b58592f1f869d2c30cd24b1dd30cb7573838da9dec
newtonsoft.json 13.0.3/.signature.p7s sha512:922c0c141d7c8ae9c515083915ae651538943062a3a51d89c83020cb1723fc67336524681f5fa56cbcc5fc81198d3d9f9040e6e329579443e443b09671fa921b
newtonsoft.json 13.0.3/LICENSE.md size:1104
newtonsoft.json 13.0.3/LICENSE.md sha3-512:e83b382b64228c0b7f3311033879ff76278d2bd877fb38b083701d64aa51942f3b274c8a5a9df819977358ca8dea63009e676f823c66a26054742b3c664f1981
newtonsoft.json 13.0.3/LICENSE.md sha512:b25e04f59a2b01df173321ffc79f77f49b70032757d04ef84b6d85674fd5cd5dded584f8eb8d3d3a02b6838777d114ecd46d38551e44efb0e08647baea9af4a3
newtonsoft.json 13.0.3/Newtonsoft.Json.nuspec size:2413
newtonsoft.json 13.0.3/Newtonsoft.Json.nuspec sha3-512:1e93be6bfb10a8e7a7395cc28f78c4dd6eece817755b590f054aae6738792b61d229261929baae424908e9ee660579cda2b8020ddc0be55c6ab71f90b7b61072
newtonsoft.json 13.0.3/Newtonsoft.Json.nuspec sha512:323d49f5fdde0c1c1939407e326ba7f802da740edf7de241cc3a87de5681d3c1354b92ebd9bf9f40f23332676b48c2810433eb36ef1d52f74e8265b6ddc35bf1
newtonsoft.json 13.0.3/README.md size:1963
newtonsoft.json 13.0.3/README.md sha3-512:7e396aa3b581569bfa04a2f0b45a5a4dd45a21bef9ebe113001b4362c884b5fb8f19eb2182c5a582de8837164a291a5c46aeb0ac6dca8eac8648c7738963a3a2
newtonsoft.json 13.0.3/README.md sha512:c10132de14eb362d99c518a9150cf5da6b833fbdb5448e05dc6a28790d84b1204ff5a1c388f5ca50ff7a3e6b13852a4ea207772dd3ea9fabb7b42f3fc723be74
newtonsoft.json 13.0.3/[Content_Types].xml size:653
newtonsoft.json 13.0.3/[Content_Types].xml sha3-512:f2b92db55ff4124c75289bf254823a7f46d769d29e343edc1d71026d7b69989e6883317f4b48cd3f216dd09dd835c954c775c299318bf3fa627584516924153d
newtonsoft.json 13.0.3/[Content_Types].xml sha512:5c4f41ba84d38b8b1d18e92d49d3677e74387deb3f3f26878632f05792df6d7e2355f65c805c8332829301025d239fe654d3d74fb68b6ecdc3a09a9168a7fd35
newtonsoft.json 13.0.3/_rels/.rels size:509
newtonsoft.json 13.0.3/_rels/.rels sha3-512:510fad4b8a8bec26f553ceaf1c102eb3d225d82037866d859b0b5f7649d7864c515f358eac0497f7d6c330f5bdda63fe8cf91aed8426bc3c9ee1112c7538bb48
newtonsoft.json 13.0.3/_rels/.rels sha512:1118903a78224c043ed6787713bbf2920e95ac338b0926d26e6d01294880df61324f7d1bc5bc1a4eb495c6f1c1d460c276ce974dacc24fa9b8f4c945bb85b560
newtonsoft.json 13.0.3/lib/net20/Newtonsoft.Json.dll size:580880
newtonsoft.json 13.0.3/lib/net20/Newtonsoft.Json.dll sha3-512:36f24c220eb8e94f3e829a971a7056d2c822fb6aee3766eadc7c823056be266c2dc5d86d99148290343a61c9e70778597f8cbd2eb195098ad76a5c1b0e80838c
newtonsoft.json 13.0.3/lib/net20/Newtonsoft.Json.dll sha512:a3f7df6f4478b3ba98d3a24f974d4bfcf107cadd8193b717380e344225e6b94fe9a1ebccc3821000d24f2e63e78950202d9817d67aefa0eeb806f71dae70d8f5
newtonsoft.json 13.0.3/lib/net20/Newtonsoft.Json.xml size:609898
newtonsoft.json 13.0.3/lib/net20/Newtonsoft.Json.xml sha3-512:afbf4de22480151f58a721306a3592eb321edd652395d9a011f229cd00dff0b03094fdc554202e220c8e6068052c8df963d86546f376d7d8282f8630000d4956
newtonsoft.json 13.0.3/lib/net20/Newtonsoft.Json.xml sha512:43f16626378766d376d6c0338ed925b60336d13d3bb131b295efb8803bf388fb86dded441cd077b7f0e94a676d44112991827c5a776af5f4445ebc385bf5b541
newtonsoft.json 13.0.3/lib/net35/Newtonsoft.Json.dll size:515856
newtonsoft.json 13.0.3/lib/net35/Newtonsoft.Json.dll sha3-512:4e4965ad1b8d30160660694e750222d00b67d64d4f659b50f8567d37dece8a8c868ee0cb001621b9072c1fcf2a5fd3d42259a87e973dc92c621010c314fd435f
newtonsoft.json 13.0.3/lib/net35/Newtonsoft.Json.dll sha512:378b3c4af19be84bd3abfbb622b7a4e09cbaed78b03080c9e80b8c2b421b8b61a8ed5e3c6565b4a530a19865b3191d724128cfcec99315eb542b85cfc16a0e2e
newtonsoft.json 13.0.3/lib/net35/Newtonsoft.Json.xml size:554990
newtonsoft.json 13.0.3/lib/net35/Newtonsoft.Json.xml sha3-512:ba4902e2cd5052f4c0b6a334d6a101b7f30d42de05655bc59297d19eaaa878c7a3e07bfd120e48ce877e1da418cdd0beb978ab5731ed31c48ae7089c073979d4
newtonsoft.json 13.0.3/lib/net35/Newtonsoft.Json.xml sha512:9a2a2f7136aa88eeb65973adac0d4a46e5fbb133b5a656e5da528b0f338946b3bfbae6c4e99613a6d37b7b64776acab45ff65a8ed3b35b354bafe29ef0304bf8
newtonsoft.json 13.0.3/lib/net40/Newtonsoft.Json.dll size:584976
newtonsoft.json 13.0.3/lib/net40/Newtonsoft.Json.dll sha3-512:e65075e5c70cde81d868144a52be44b9b91e0784f3d0e8bf0aa96d122f0e871e1e1c1ac6c5ddaa028f5acb5974dcf45461965193e09b4c18ca2710d9b9082e4a
newtonsoft.json 13.0.3/lib/net40/Newtonsoft.Json.dll sha512:b3e13a9fbb0ec4bfc79aab7a81eb884de1261c2bccd391a31a2f7c6aa547624042094781372c23d862a98847672f89317d5f6f9f035844bee2fd08ad6aa84711
newtonsoft.json 13.0.3/lib/net40/Newtonsoft.Json.xml size:566909
newtonsoft.json 13.0.3/lib/net40/Newtonsoft.Json.xml sha3-512:0f767e98711352cdf9b7ca10e7f10c98487e853b2076df9f172a79ef3373b2f3834034cc9214f07c58f5542bb1d1832d99aa35dfd4c592a9e580c72d217ab31e
newtonsoft.json 13.0.3/lib/net40/Newtonsoft.Json.xml sha512:94d9b930bb57d99a521b43c87e5cba9a3d3540b78249c4af1a5a8d95739f8a8bc3c80cf4cbe6776b71488b9e943e851d398f2241b3bd63bbbf007a3b4ce4896a
newtonsoft.json 13.0.3/lib/net45/Newtonsoft.Json.dll size:711952
newtonsoft.json 13.0.3/lib/net45/Newtonsoft.Json.dll sha3-512:dc52f0c18ef4dcb63d2e34ac93d8e80255f4f0efbb41db3e74acd22b7c106c4b36ab0e0f42d6e12d77d4f66cc0a8a8c8c7f94ed69e091d8987295623efc3986f
newtonsoft.json 13.0.3/lib/net45/Newtonsoft.Json.dll sha512:56eb7f070929b239642dab729537dde2c2287bdb852ad9e80b5358c74b14bc2b2dded910d0e3b6304ea27eb587e5f19db0a92e1cbae6a70fb20b4ef05057e4ac
newtonsoft.json 13.0.3/lib/net45/Newtonsoft.Json.xml size:713541
newtonsoft.json 13.0.3/lib/net45/Newtonsoft.Json.xml sha3-512:ea0bd2e6da811dfa8bf4610938d56408bf376538f411f44602e616381cb26209f49207c753a578c3a1846a8e948f4706c7cc019ecd2f9a3736deb0e951442849
newtonsoft.json 13.0.3/lib/net45/Newtonsoft.Json.xml sha512:7db8aac5ff9b7a202a00d8acebce85df14a7af76b72480921c96b6e01707416596721afa1fa1a9a0563bf528df3436155abc15687b1fee282f30ddcc0ddb9db7
newtonsoft.json 13.0.3/lib/net6.0/Newtonsoft.Json.dll size:712464
newtonsoft.json 13.0.3/lib/net6.0/Newtonsoft.Json.dll sha3-512:bb683f05316b3cdbf4af3c6f2d5367eb8387b0c9cbb9803e27da6b60b6e4fd305e48bb525ede6c9233be2fd100d1534f2dd6ef3b8b33d5a50ad20446d238a883
newtonsoft.json 13.0.3/lib/net6.0/Newtonsoft.Json.dll sha512:6a644bfd4544950ed2d39190393b716c8314f551488380ec8bd35b5062aa143342dfd145e92e3b6b81e80285cac108d201b6bbd160cb768dc002c49f4c603c0b
newtonsoft.json 13.0.3/lib/net6.0/Newtonsoft.Json.xml size:710990
newtonsoft.json 13.0.3/lib/net6.0/Newtonsoft.Json.xml sha3-512:66f36300439222867284445caeb9f623a4003c197ec20a1f9e4458f9340a17a2ac018705b570d3f867901b2a15003fc14d8eaf702d447255612dbec9e070006b
newtonsoft.json 13.0.3/lib/net6.0/Newtonsoft.Json.xml sha512:a1fe79a0b8ebd977472f6bd32fafe7bbc6cf9eeab8d3ef4fa6a7d2ab2a34ce5db423a7c5e81f5254df61c03deb53b03f21b16d4a71ec6d828256f59caa6b7d82
newtonsoft.json 13.0.3/lib/netstandard1.0/Newtonsoft.Json.dll size:680720
newtonsoft.json 13.0.3/lib/netstandard1.0/Newtonsoft.Json.dll sha3-512:d0b51c94e312d30d4bcc2d0dc01153697a9dc8d8611e34b44e14f8d02b95b3dd3a656f385c3270b3ef08d3f2bac3c14b177245747208d57e9a51c8d926a9b169
newtonsoft.json 13.0.3/lib/netstandard1.0/Newtonsoft.Json.dll sha512:21c4c28c26fbc207439dfab1cc22683741e70c07efc92d11b9f50482c0c60bccf6fec7c6860f3eeb30a186b00141647c7fc53aab222260c82675ac9b2e6b8951
newtonsoft.json 13.0.3/lib/netstandard1.0/Newtonsoft.Json.xml size:692186
newtonsoft.json 13.0.3/lib/netstandard1.0/Newtonsoft.Json.xml sha3-512:0f76472ad16ef9c40f9488e7111bbd5fcf5eb2975a7f06e8e38ba71630f81287f7ac437fd6c48cca7edb98ff11514aa86ea17c1318fa7e530c786827c6487bf0
newtonsoft.json 13.0.3/lib/netstandard1.0/Newtonsoft.Json.xml sha512:b289f0d991f283ad5e7bb0e660865be55fc038a535c6b0495482cd32b31201610da04b1c4114191e4ab0bffc78a2432b05b28a69b266d34a2666d33d4c346a6b
newtonsoft.json 13.0.3/lib/netstandard1.3/Newtonsoft.Json.dll size:699664
newtonsoft.json 13.0.3/lib/netstandard1.3/Newtonsoft.Json.dll sha3-512:f2a1439d359c468234ba8a901f7993215c6a93ba420d49dee6a767543204f4f7755cdda68f572a18128715874cf8567fcb852b83bbd5733ac5de0705ce932f75
newtonsoft.json 13.0.3/lib/netstandard1.3/Newtonsoft.Json.dll sha512:32a1f165a8dd73330a480d663b6628f1f916fc04a7e8c7b0b7bd4d4bbadfc28cfa37ede48e19e270ab4fcd74fea404d706d279e081f2228c0f4fc670cf65e739
newtonsoft.json 13.0.3/lib/netstandard1.3/Newtonsoft.Json.xml size:700392
newtonsoft.json 13.0.3/lib/netstandard1.3/Newtonsoft.Json.xml sha3-512:96f77529c675b68204d89204bc1627b6970532e49d17a81983d7472f1524452bb0e1d8091072fbf5fc9965aaa3a8a68317d5e4bb5f2a0ffa9925f4c047aa35c1
newtonsoft.json 13.0.3/lib/netstandard1.3/Newtonsoft.Json.xml sha512:a07f508874c5ef3d767265f15f0bbf5132f4ed3222fe19200ef398638b5d0afb9134f00517a9aa6f3e2541a275fd57e4d4331f324f81f93ffd13497b1c2818e7
newtonsoft.json 13.0.3/lib/netstandard2.0/Newtonsoft.Json.dll size:705296
newtonsoft.json 13.0.3/lib/netstandard2.0/Newtonsoft.Json.dll sha3-512:9a47911cfcc8795d856883f8f5ce60adccacf201d68263919aebc838923a3c49e8c0d047e06a36daee117f7a3078b2dd7224b57665939a3fc5c68e30ad1f483b
newtonsoft.json 13.0.3/lib/netstandard2.0/Newtonsoft.Json.dll sha512:0a6271051ef7b3fa26e66305bc18098890164f26661bf4d53782fa21f88c2a52b118a244df8841e4a176ce7c458fad063b9dff1a90cac2513acd55d1f4712f34
newtonsoft.json 13.0.3/lib/netstandard2.0/Newtonsoft.Json.xml size:712253
newtonsoft.json 13.0.3/lib/netstandard2.0/Newtonsoft.Json.xml sha3-512:e84203576daea321eed911c8d2bdb4bbcf2dd9f46fb2ff3aa9baf6d0680239f1608a42909d15592325227a3865686ced71815a7218404e159f9cacabe6e2d9c3
newtonsoft.json 13.0.3/lib/netstandard2.0/Newtonsoft.Json.xml sha512:d540e8ab4b89d818e686da67b5e61d0fb0833cc70c8474a27781b080221e5897a8d4594fc02e710ec2c76f4b7fe2a62cb8ae07fe53b493c1ffdd648295acb69c
newtonsoft.json 13.0.3/package/services/metadata/core-properties/d209b95bc94842f88c554aec290ef888.psmdcp size:729
newtonsoft.json 13.0.3/package/services/metadata/core-properties/d209b95bc94842f88c554aec290ef888.psmdcp sha3-512:19bb892f64f824cc44fb7aafb373038aa75b66c4e60cbd60094f6f25ee3991d02678111e7c67706b5eb3a519de87e0939f8bd2e3f39ba90641eef3735e6991bc
newtonsoft.json 13.0.3/package/services/metadata/core-properties/d209b95bc94842f88c554aec290ef888.psmdcp sha512:f75973ae808afa822870fd44603bbc5ee43c10de296ac342a963606e377917ad39ec74881c9a9936227956a38bffdbae97d59558d42b5351e8d43cbfe404288e
newtonsoft.json 13.0.3/packageIcon.png size:8956
newtonsoft.json 13.0.3/packageIcon.png sha3-512:567e522669225d192e16150eed2f36f28017a386ee095ed254784141ae2dcb0d87e2f9f150686692c0debba456afb8f452f7a9480c4f38ccfcbf040b4146592e
newtonsoft.json 13.0.3/packageIcon.png sha512:427a4967f8888c2c8f18ed82046b51d260e9d73018473da642869e483572f2b937bd4435d67e7963197478a002acf6304309d4d53f047442bd430445f9a94ba5
```

### Facts shared between files

Restore checks each restored package against the `dependencies.sum` of the packages that depend on it. The generator makes the same comparison across `packages.sum` and both dependency files.

System.IO.Pipelines 9.0.1 and System.Text.Encodings.Web 9.0.1 are in the project graph and in the dependency file for System.Text.Json 9.0.1. All 6 facts that the dependency file shares with `packages.sum` match. They are the package `size`, the package `sha512` and the `sha512` of `files.sum` for each package. The same-commit note above applies to System.IO.Pipelines 9.0.1 and System.Text.Encodings.Web 9.0.1. If `pack` had left those entries out, System.Text.Json 9.0.1 would give restore nothing to compare, and `packages.sum` and the log would cover those packages.

No package in the project graph has an entry in the dependency file for Newtonsoft.Json 13.0.3.

No package version appears in both dependency files, so these examples do not exercise the rule that two `dependencies.sum` files must agree.

## 4. Other packages in the project graph

These packages are also embedded-signature-style. Both lists are detached.

### System.IO.Pipelines 9.0.1

[`packages/system.io.pipelines/9.0.1/files.sum`](packages/system.io.pipelines/9.0.1/files.sum)

```text
# nuget-checksum/v1
system.io.pipelines 9.0.1/.signature.p7s size:25625
system.io.pipelines 9.0.1/.signature.p7s sha3-512:b8ba078dac053a0348f4a155b13e400d0e8f085d1edfb1b953f43f323c72d33e90d9771079c5e7ea96f35fa2bc147a2af5ee6b3f3e297606974067a60e031931
system.io.pipelines 9.0.1/.signature.p7s sha512:30024e6c0c0f18406a9d216d967dda083ec4be3739e96ca66fbfeeccf38272f5df79d128dddf5c3f09ada5e73a0e8adf9b7e91e85425c71a6dc6563c68599fcc
system.io.pipelines 9.0.1/Icon.png size:2140
system.io.pipelines 9.0.1/Icon.png sha3-512:6258b64dec42b256d850e9cee06c9a30b79aaab88ce716cf3e1ca504ecadca30ec85bd6c3577122aef7ae3dd12cadf047fadba4bf20f20d90ff6d6488834caa8
system.io.pipelines 9.0.1/Icon.png sha512:6f4243cc295442eaca7a9358b8eaebfb9dd75a95d67ed25fbb4fa82315ac8e1496fa6a7df59fe7c3eea7be0341c48c3e5ffd76a8c9f4fcb9e2d433d32cac1158
system.io.pipelines 9.0.1/LICENSE.TXT size:1139
system.io.pipelines 9.0.1/LICENSE.TXT sha3-512:9bc18fb4b3773440ca682e3677942b237d06c2701764bb70066f111f265b3238f2c1d86107c3f2ee228249aa1389f2984573fefc6d8a43b88768f2b21831754e
system.io.pipelines 9.0.1/LICENSE.TXT sha512:430f0a57ff6be9cb03316eb7312b70f5a2eb44175edacac242a9fd329257ae52c03de8add8a957cd3a336f99fd638eb89d8d3d1338525d5be21d8f4e22f86f97
system.io.pipelines 9.0.1/PACKAGE.md size:1816
system.io.pipelines 9.0.1/PACKAGE.md sha3-512:9be133eaec13837c123bc773de00ff70fe168dfaa7b3624fb89dbf1f718fff7cd7b086272ee1c26c9a8f6644e644d42df1062b3eaef33eca6142d52bb551feaa
system.io.pipelines 9.0.1/PACKAGE.md sha512:0db33eea0d3d134d2c5c6234e8cebfd72b202481255bb29998cd890545c0d7a1e3827b95f25606da20ec6aaa6ed5f7e3fdfa07e47816e228af6487e1358265a6
system.io.pipelines 9.0.1/System.IO.Pipelines.nuspec size:1797
system.io.pipelines 9.0.1/System.IO.Pipelines.nuspec sha3-512:6e7226de4a951dd8804cfc98fb61975cce40cc53f90408bd7842d29343a1320a4d948b427819ff6e44c231dcfa30f1ccf30db95644c4f0bd770319ce0324a957
system.io.pipelines 9.0.1/System.IO.Pipelines.nuspec sha512:7d64dede65b2ce5225b3290144e0064350e001f5581bfdf1adf433adcb4f01f01d2a32b61d0173101072b930ffb48649705d941b275d7aa28d309ff8baa6f8ac
system.io.pipelines 9.0.1/THIRD-PARTY-NOTICES.TXT size:75640
system.io.pipelines 9.0.1/THIRD-PARTY-NOTICES.TXT sha3-512:c7e327aa1f8bad3bdad8efef3b714785a0239267867850335f2f0a128baff8e32f2f3a34626b4809167e914b8851fc1bbd57f1b23b9e87714f6d2911c5f81d7d
system.io.pipelines 9.0.1/THIRD-PARTY-NOTICES.TXT sha512:b72235220124c1f70419ddccc3c961b73cfb59a11c927bd8e0190400c6b42b793da52018ed00ed8f0b0e682637dbb4b987988862dcadd069831e2c62b8bbea2e
system.io.pipelines 9.0.1/[Content_Types].xml size:844
system.io.pipelines 9.0.1/[Content_Types].xml sha3-512:ae2692e2e6ed94367a1d9af5ebbf01070d94b6f250effed92a4f257581b136a353fdc2eaa121ec11af9ca1aa7ef51b0ae1ecab2301c9724086ba6bfde0b0c9cc
system.io.pipelines 9.0.1/[Content_Types].xml sha512:38b87219e5ddf8848ec89fcedef2bd19aa18e325a31a88b692ad8dd4c1b75aa5dbccaf869a0e33eaec40577c31680127ed71343a6ab0f433afed3718d3821c71
system.io.pipelines 9.0.1/_rels/.rels size:513
system.io.pipelines 9.0.1/_rels/.rels sha3-512:85fc8561beb179d9f14cf60de24629774782666c14c31d944058d2b10570473860c57107bf1884f92f2ac77d0bc232723c0e56b24d967b76ce004e13885d0d8f
system.io.pipelines 9.0.1/_rels/.rels sha512:1d2ad4ff5b529b21323df186358bcd3d3d905dab4541243e10b3c02697e480b328b1ebcded742833f162a46d4388db7b6f5ad1a5f814901a47822ffc5001d818
system.io.pipelines 9.0.1/buildTransitive/net461/System.IO.Pipelines.targets size:631
system.io.pipelines 9.0.1/buildTransitive/net461/System.IO.Pipelines.targets sha3-512:492bcf5eecb1e2d7054f8d87d279c4af21f964a15c8dbdfd5c82bea24dcb8070c80856b456f7181c49cb7346ee5cd82c59580f33670c9f2cb561a20be78e23be
system.io.pipelines 9.0.1/buildTransitive/net461/System.IO.Pipelines.targets sha512:26f0668ea5789ec3ad5ab779ef2c2cf415254dae610a5ed48b1adb8f46c8cf15f7eb82dabe81033bd8c002a1197433e61bbb9d63144ddb1ba1b951f3eb952ba6
system.io.pipelines 9.0.1/buildTransitive/net462/_._ size:0
system.io.pipelines 9.0.1/buildTransitive/net462/_._ sha3-512:a69f73cca23a9ac5c8b567dc185a756e97c982164fe25859e0d1dcc1475c80a615b2123af1f5f94c11e3e9402c3ac558f500199d95b6d3e301758586281dcd26
system.io.pipelines 9.0.1/buildTransitive/net462/_._ sha512:cf83e1357eefb8bdf1542850d66d8007d620e4050b5715dc83f4a921d36ce9ce47d0d13c5d85f2b0ff8318d2877eec2f63b931bd47417a81a538327af927da3e
system.io.pipelines 9.0.1/buildTransitive/net8.0/_._ size:0
system.io.pipelines 9.0.1/buildTransitive/net8.0/_._ sha3-512:a69f73cca23a9ac5c8b567dc185a756e97c982164fe25859e0d1dcc1475c80a615b2123af1f5f94c11e3e9402c3ac558f500199d95b6d3e301758586281dcd26
system.io.pipelines 9.0.1/buildTransitive/net8.0/_._ sha512:cf83e1357eefb8bdf1542850d66d8007d620e4050b5715dc83f4a921d36ce9ce47d0d13c5d85f2b0ff8318d2877eec2f63b931bd47417a81a538327af927da3e
system.io.pipelines 9.0.1/buildTransitive/netcoreapp2.0/System.IO.Pipelines.targets size:631
system.io.pipelines 9.0.1/buildTransitive/netcoreapp2.0/System.IO.Pipelines.targets sha3-512:2fbb579efeb793aaab2b5643948d22ed43a9d635366ac071b6f206837df503056c0d539edb91aa4dd0a3847e85b3237715031dd031751a73eda7fc601e3a15f0
system.io.pipelines 9.0.1/buildTransitive/netcoreapp2.0/System.IO.Pipelines.targets sha512:e774b72ba242d56f4e57e51901046f60c7b7ba67fe386e961cc9b8cc5a646b6930f0bc4e191c26f206241a014093e94e1a37c06f09811dea33ef019c55084a04
system.io.pipelines 9.0.1/lib/net462/System.IO.Pipelines.dll size:84776
system.io.pipelines 9.0.1/lib/net462/System.IO.Pipelines.dll sha3-512:ae76f6ac01e2e4328603e62806a8479347d9e5fe5d1e9d12da203e9810552d66c2295d6b495845556232293de922870587fe651cad087114d8a9b229601a8cdd
system.io.pipelines 9.0.1/lib/net462/System.IO.Pipelines.dll sha512:3c4f727e2f2d7e78483ae2496ae09001bbfb7d485a30fd574ff253ae7f52cfe4e16307342fdcebac24ddce9d01f2fa00c355abec55d41ca14c85129930ca9047
system.io.pipelines 9.0.1/lib/net462/System.IO.Pipelines.xml size:41108
system.io.pipelines 9.0.1/lib/net462/System.IO.Pipelines.xml sha3-512:af89e27c42d0586406e73ce382aedbf82b2311c0840da30f1ee84239de75cabf42237709ea5ca24941e527239b7ce160606dea0b63625f2355ecd7565d12b222
system.io.pipelines 9.0.1/lib/net462/System.IO.Pipelines.xml sha512:ed251bb3b579e039f787ab46cbb18708e474802dff33a0f6ac0557dff04a5512e06f681cfa68420eef353a2fc5e0168548b16d063fc40b51b0e22736dda198df
system.io.pipelines 9.0.1/lib/net8.0/System.IO.Pipelines.dll size:77608
system.io.pipelines 9.0.1/lib/net8.0/System.IO.Pipelines.dll sha3-512:2c0faa59952f61b2cfe03da1cbe62377165e096aa7a68f2ce1931cf933cf0f996ac24a158d0319a2c443af487c75ae1ec5442babb1d46282cff72bb511e24298
system.io.pipelines 9.0.1/lib/net8.0/System.IO.Pipelines.dll sha512:a7f13edb2edb61e70b2fccfea304eab2b0e19d21308202e0ed8f32d0761f185fc7913fe2955002099b66572182885d851310932260e85633ccc1c1fff89760e8
system.io.pipelines 9.0.1/lib/net8.0/System.IO.Pipelines.xml size:41108
system.io.pipelines 9.0.1/lib/net8.0/System.IO.Pipelines.xml sha3-512:af89e27c42d0586406e73ce382aedbf82b2311c0840da30f1ee84239de75cabf42237709ea5ca24941e527239b7ce160606dea0b63625f2355ecd7565d12b222
system.io.pipelines 9.0.1/lib/net8.0/System.IO.Pipelines.xml sha512:ed251bb3b579e039f787ab46cbb18708e474802dff33a0f6ac0557dff04a5512e06f681cfa68420eef353a2fc5e0168548b16d063fc40b51b0e22736dda198df
system.io.pipelines 9.0.1/lib/net9.0/System.IO.Pipelines.dll size:78648
system.io.pipelines 9.0.1/lib/net9.0/System.IO.Pipelines.dll sha3-512:16ab7e742b89be2edeee9dd6974bac57ae22283efe755a0cde09419ab0ad2ddbefda95625f8f91554c5ca7eeda4bc33ff88b417bf226382578e5404ea59b07d5
system.io.pipelines 9.0.1/lib/net9.0/System.IO.Pipelines.dll sha512:cb673cd588ad8c789c905e247e76d9cb11f341683e3028e25900795e4951c31ce38af905112d02bfa78d6fdc16cf065fe8377eab9dbcd72a4a353bf4dc6f6c02
system.io.pipelines 9.0.1/lib/net9.0/System.IO.Pipelines.xml size:41108
system.io.pipelines 9.0.1/lib/net9.0/System.IO.Pipelines.xml sha3-512:af89e27c42d0586406e73ce382aedbf82b2311c0840da30f1ee84239de75cabf42237709ea5ca24941e527239b7ce160606dea0b63625f2355ecd7565d12b222
system.io.pipelines 9.0.1/lib/net9.0/System.IO.Pipelines.xml sha512:ed251bb3b579e039f787ab46cbb18708e474802dff33a0f6ac0557dff04a5512e06f681cfa68420eef353a2fc5e0168548b16d063fc40b51b0e22736dda198df
system.io.pipelines 9.0.1/lib/netstandard2.0/System.IO.Pipelines.dll size:84792
system.io.pipelines 9.0.1/lib/netstandard2.0/System.IO.Pipelines.dll sha3-512:cdaced131690a23babc2a4f216cbc23ee23daac5d0c4476b90a10a69d656ea14223f446f0b389220abcd2fc1ecb52574be099e84c457d55d0cb7022daf406f82
system.io.pipelines 9.0.1/lib/netstandard2.0/System.IO.Pipelines.dll sha512:d229ebc1ff03ac26acd69fb709c4687510d053d806e32635c99aacec68d73fa0ed00a732ff5f3d80b3e09458a1a0009d899913672e9d605e0f7ca305bdbb8f0f
system.io.pipelines 9.0.1/lib/netstandard2.0/System.IO.Pipelines.xml size:41108
system.io.pipelines 9.0.1/lib/netstandard2.0/System.IO.Pipelines.xml sha3-512:af89e27c42d0586406e73ce382aedbf82b2311c0840da30f1ee84239de75cabf42237709ea5ca24941e527239b7ce160606dea0b63625f2355ecd7565d12b222
system.io.pipelines 9.0.1/lib/netstandard2.0/System.IO.Pipelines.xml sha512:ed251bb3b579e039f787ab46cbb18708e474802dff33a0f6ac0557dff04a5512e06f681cfa68420eef353a2fc5e0168548b16d063fc40b51b0e22736dda198df
system.io.pipelines 9.0.1/package/services/metadata/core-properties/e25ead2ef3d54684b31bdee837daeabc.psmdcp size:793
system.io.pipelines 9.0.1/package/services/metadata/core-properties/e25ead2ef3d54684b31bdee837daeabc.psmdcp sha3-512:e1080ba76726e1d3873f12ea3932d8122761338ccc4adbc0f8da95f60a27e984086c8b0af0eee972b44793e5c5a12ded8368c68789e887582935513a6a14f5a7
system.io.pipelines 9.0.1/package/services/metadata/core-properties/e25ead2ef3d54684b31bdee837daeabc.psmdcp sha512:8a724a97c80cbaae41e3ef03099c9d068a26504e0afc92aee2564b5956075066b03415ac7a2d32568a1ddd2c8ef17d5ffa29770b2e330b27ea55939f58d6eb51
system.io.pipelines 9.0.1/useSharedDesignerContext.txt size:0
system.io.pipelines 9.0.1/useSharedDesignerContext.txt sha3-512:a69f73cca23a9ac5c8b567dc185a756e97c982164fe25859e0d1dcc1475c80a615b2123af1f5f94c11e3e9402c3ac558f500199d95b6d3e301758586281dcd26
system.io.pipelines 9.0.1/useSharedDesignerContext.txt sha512:cf83e1357eefb8bdf1542850d66d8007d620e4050b5715dc83f4a921d36ce9ce47d0d13c5d85f2b0ff8318d2877eec2f63b931bd47417a81a538327af927da3e
```

### System.Text.Encodings.Web 9.0.1

[`packages/system.text.encodings.web/9.0.1/files.sum`](packages/system.text.encodings.web/9.0.1/files.sum)

```text
# nuget-checksum/v1
system.text.encodings.web 9.0.1/.signature.p7s size:25616
system.text.encodings.web 9.0.1/.signature.p7s sha3-512:548d6982c85ec4eff9c866c03c5bed84670f7c01f961d859f418c542010c62c9e26dae603bb38e0b60af345656352afd287362e9034a3d6e5e3916d92ab9339f
system.text.encodings.web 9.0.1/.signature.p7s sha512:ac3cad68ee2d0a46d18c202db6d1223a21e9dc9913df78985fbed4fbda7907c91eab9e8b3cf5ca68add2ebdf3d827fcec7a6c63e0eef1cabce5146979d90b973
system.text.encodings.web 9.0.1/Icon.png size:2140
system.text.encodings.web 9.0.1/Icon.png sha3-512:6258b64dec42b256d850e9cee06c9a30b79aaab88ce716cf3e1ca504ecadca30ec85bd6c3577122aef7ae3dd12cadf047fadba4bf20f20d90ff6d6488834caa8
system.text.encodings.web 9.0.1/Icon.png sha512:6f4243cc295442eaca7a9358b8eaebfb9dd75a95d67ed25fbb4fa82315ac8e1496fa6a7df59fe7c3eea7be0341c48c3e5ffd76a8c9f4fcb9e2d433d32cac1158
system.text.encodings.web 9.0.1/LICENSE.TXT size:1139
system.text.encodings.web 9.0.1/LICENSE.TXT sha3-512:9bc18fb4b3773440ca682e3677942b237d06c2701764bb70066f111f265b3238f2c1d86107c3f2ee228249aa1389f2984573fefc6d8a43b88768f2b21831754e
system.text.encodings.web 9.0.1/LICENSE.TXT sha512:430f0a57ff6be9cb03316eb7312b70f5a2eb44175edacac242a9fd329257ae52c03de8add8a957cd3a336f99fd638eb89d8d3d1338525d5be21d8f4e22f86f97
system.text.encodings.web 9.0.1/PACKAGE.md size:5025
system.text.encodings.web 9.0.1/PACKAGE.md sha3-512:a1be235899dcc811e8e4e58f42236beccf6c53a0b619f08b3941c22addc883842d443f49d9e39c43b1c4b98c6a7f45b10ffd37adb15888c57dc17bd9ef659b5d
system.text.encodings.web 9.0.1/PACKAGE.md sha512:fc9117a8231e610e124ea734f7fdd88ed770d2f4c8e60b8f06fcc0a405106c1b4b4ef1cd4ee4386fbb054f6e80daadd5a4cb8a7611046f9db7998ed2543bf938
system.text.encodings.web 9.0.1/System.Text.Encodings.Web.nuspec size:1932
system.text.encodings.web 9.0.1/System.Text.Encodings.Web.nuspec sha3-512:4816b0bc3edd0dde5a5297750f942266c1bd420d8be0b78347fdfb601a6e4021bc48784304b4f86680bdf20abd915ab3ae2b8c7b161ebf661ce19a80b20a8d14
system.text.encodings.web 9.0.1/System.Text.Encodings.Web.nuspec sha512:97efee02a1bb8bb0a2733b38a14d6050fbedca0c161484fecae0a4d1242783ac8b8064d28bf0d82608bf2c83946c65788c49716ad003ef90be3cb43818fc11b0
system.text.encodings.web 9.0.1/THIRD-PARTY-NOTICES.TXT size:75640
system.text.encodings.web 9.0.1/THIRD-PARTY-NOTICES.TXT sha3-512:c7e327aa1f8bad3bdad8efef3b714785a0239267867850335f2f0a128baff8e32f2f3a34626b4809167e914b8851fc1bbd57f1b23b9e87714f6d2911c5f81d7d
system.text.encodings.web 9.0.1/THIRD-PARTY-NOTICES.TXT sha512:b72235220124c1f70419ddccc3c961b73cfb59a11c927bd8e0190400c6b42b793da52018ed00ed8f0b0e682637dbb4b987988862dcadd069831e2c62b8bbea2e
system.text.encodings.web 9.0.1/[Content_Types].xml size:844
system.text.encodings.web 9.0.1/[Content_Types].xml sha3-512:ae2692e2e6ed94367a1d9af5ebbf01070d94b6f250effed92a4f257581b136a353fdc2eaa121ec11af9ca1aa7ef51b0ae1ecab2301c9724086ba6bfde0b0c9cc
system.text.encodings.web 9.0.1/[Content_Types].xml sha512:38b87219e5ddf8848ec89fcedef2bd19aa18e325a31a88b692ad8dd4c1b75aa5dbccaf869a0e33eaec40577c31680127ed71343a6ab0f433afed3718d3821c71
system.text.encodings.web 9.0.1/_rels/.rels size:519
system.text.encodings.web 9.0.1/_rels/.rels sha3-512:9eba3d4abdbc0513bb70d55d78834ec5fd44efeb4acee05a0a2598624e18c468597cc8b177314732198a4beff45e0081227055f081d3c13466a766a5fc3ac08d
system.text.encodings.web 9.0.1/_rels/.rels sha512:6c8f330dfcb1f305a0755cd68236f8f73787e86fb9713d357c83f8a73a44543cbe02b1bd5aa1d716c2dd154f517115d0659158b96395b2115865c1b94cdf8cb7
system.text.encodings.web 9.0.1/buildTransitive/net461/System.Text.Encodings.Web.targets size:649
system.text.encodings.web 9.0.1/buildTransitive/net461/System.Text.Encodings.Web.targets sha3-512:ad44203d70c913ee4a05927eff3a3297a638dfde0caac010df3dc9836000c7a7afb15d36375b7ac2269814f7ceaed33cf698e14fa3f03fa135e2b2d15a70012f
system.text.encodings.web 9.0.1/buildTransitive/net461/System.Text.Encodings.Web.targets sha512:619437afd236ba8637c7f90c08443f5fddfc19901d541a700d2a6c713d9fa4cde64cb7747b3315e163df7dabdf23553ff4f786baaa1f393cc66fa6973db3a37a
system.text.encodings.web 9.0.1/buildTransitive/net462/_._ size:0
system.text.encodings.web 9.0.1/buildTransitive/net462/_._ sha3-512:a69f73cca23a9ac5c8b567dc185a756e97c982164fe25859e0d1dcc1475c80a615b2123af1f5f94c11e3e9402c3ac558f500199d95b6d3e301758586281dcd26
system.text.encodings.web 9.0.1/buildTransitive/net462/_._ sha512:cf83e1357eefb8bdf1542850d66d8007d620e4050b5715dc83f4a921d36ce9ce47d0d13c5d85f2b0ff8318d2877eec2f63b931bd47417a81a538327af927da3e
system.text.encodings.web 9.0.1/buildTransitive/net8.0/_._ size:0
system.text.encodings.web 9.0.1/buildTransitive/net8.0/_._ sha3-512:a69f73cca23a9ac5c8b567dc185a756e97c982164fe25859e0d1dcc1475c80a615b2123af1f5f94c11e3e9402c3ac558f500199d95b6d3e301758586281dcd26
system.text.encodings.web 9.0.1/buildTransitive/net8.0/_._ sha512:cf83e1357eefb8bdf1542850d66d8007d620e4050b5715dc83f4a921d36ce9ce47d0d13c5d85f2b0ff8318d2877eec2f63b931bd47417a81a538327af927da3e
system.text.encodings.web 9.0.1/buildTransitive/netcoreapp2.0/System.Text.Encodings.Web.targets size:649
system.text.encodings.web 9.0.1/buildTransitive/netcoreapp2.0/System.Text.Encodings.Web.targets sha3-512:3c320344c0427cca6e2b65998459b4b61672c8ff821c2a89ebc56d4f8d801ca707a7cae9816dfeb66f491fe27f8da26a25f267f883278878757b3a8fbda95a36
system.text.encodings.web 9.0.1/buildTransitive/netcoreapp2.0/System.Text.Encodings.Web.targets sha512:21fc9d4ae13d7fcae54a377ac97069ba952c4fd60072baa8e2056fb66c8babbcd6e8b4adbb98203ed073c5d7c477ba19d298d0d17d1f8c46d74f74cc60442481
system.text.encodings.web 9.0.1/lib/net462/System.Text.Encodings.Web.dll size:79656
system.text.encodings.web 9.0.1/lib/net462/System.Text.Encodings.Web.dll sha3-512:ce451343aeed5e9f60682efa9288b9b32081da72a83295dd3092a69c98de2d54289bcbd2f71da6236bfd72830c0b8c978fb029a549e973b10aa26af493d01638
system.text.encodings.web 9.0.1/lib/net462/System.Text.Encodings.Web.dll sha512:f0467217ffb4324d3a5b6cde00b4440046ad602d192eececbfb71e4e4e35190651d62403f3277e3bf914ebf645be0bf81467f410a1fe2b0365883b319c17fd8a
system.text.encodings.web 9.0.1/lib/net462/System.Text.Encodings.Web.xml size:63180
system.text.encodings.web 9.0.1/lib/net462/System.Text.Encodings.Web.xml sha3-512:b0aa5709e73cbcc6f4568b49f060652b6a118436051ffce7515b36946d73b04696482d5179e65a3b20a883549b29665c12968367c2bf26bb6bd14d4f360ce682
system.text.encodings.web 9.0.1/lib/net462/System.Text.Encodings.Web.xml sha512:04fd344c5358e2ec1470519c760cc83c8bd2c83f919c5c432706f26227e20eb4a1f7aa7be481da64366320ad45594e45665246bda83f6a05e00c84594f7364f3
system.text.encodings.web 9.0.1/lib/net8.0/System.Text.Encodings.Web.dll size:70952
system.text.encodings.web 9.0.1/lib/net8.0/System.Text.Encodings.Web.dll sha3-512:b53f3bd38beafd260899f1e45855407558c80bdc9f40fe6a56c339c51b03ab131e8bcd2918d3b75ddce060f70c499770208c425fcce00764dd43028c4429b150
system.text.encodings.web 9.0.1/lib/net8.0/System.Text.Encodings.Web.dll sha512:00c3d63244ac401fb105094f45c44800e4283d73917464c799b359d54608d3cf2f7e106f7c3da75972cecad226e5724cb587b7b47b06a92375956bf979822850
system.text.encodings.web 9.0.1/lib/net8.0/System.Text.Encodings.Web.xml size:63180
system.text.encodings.web 9.0.1/lib/net8.0/System.Text.Encodings.Web.xml sha3-512:b0aa5709e73cbcc6f4568b49f060652b6a118436051ffce7515b36946d73b04696482d5179e65a3b20a883549b29665c12968367c2bf26bb6bd14d4f360ce682
system.text.encodings.web 9.0.1/lib/net8.0/System.Text.Encodings.Web.xml sha512:04fd344c5358e2ec1470519c760cc83c8bd2c83f919c5c432706f26227e20eb4a1f7aa7be481da64366320ad45594e45665246bda83f6a05e00c84594f7364f3
system.text.encodings.web 9.0.1/lib/net9.0/System.Text.Encodings.Web.dll size:70456
system.text.encodings.web 9.0.1/lib/net9.0/System.Text.Encodings.Web.dll sha3-512:e6747ad692a145abaa04d1d3ef9229db3a22f3f7b75750bf6df104dfd5537111cf04522ecaf3d5d5a00c04a9b576f172da42a8e3c6579044645e31e98f6b4186
system.text.encodings.web 9.0.1/lib/net9.0/System.Text.Encodings.Web.dll sha512:dbb8a6e497be74fc6dd8e610470fc0a02f4703527f38aa9baca2c6d62259805b61e2bfe0a064358b22fdb36febe9153f695ba1966c525557a6cb1174dada0e2e
system.text.encodings.web 9.0.1/lib/net9.0/System.Text.Encodings.Web.xml size:63180
system.text.encodings.web 9.0.1/lib/net9.0/System.Text.Encodings.Web.xml sha3-512:b0aa5709e73cbcc6f4568b49f060652b6a118436051ffce7515b36946d73b04696482d5179e65a3b20a883549b29665c12968367c2bf26bb6bd14d4f360ce682
system.text.encodings.web 9.0.1/lib/net9.0/System.Text.Encodings.Web.xml sha512:04fd344c5358e2ec1470519c760cc83c8bd2c83f919c5c432706f26227e20eb4a1f7aa7be481da64366320ad45594e45665246bda83f6a05e00c84594f7364f3
system.text.encodings.web 9.0.1/lib/netstandard2.0/System.Text.Encodings.Web.dll size:79664
system.text.encodings.web 9.0.1/lib/netstandard2.0/System.Text.Encodings.Web.dll sha3-512:a5a6484b7a296f563f34e2b8d0ab5522de51574ca038f0a13c9f7605f5ef1f259eba30b59e9767cffe5439abbe61cf00e98a86728fad85d47f67a247bfc0643d
system.text.encodings.web 9.0.1/lib/netstandard2.0/System.Text.Encodings.Web.dll sha512:fe92d6c6a76e5265fa3fd7d54685efde5965d13d7c066bf5f52065a8d35a61c8b7cf66611d57b8a06afb7313cab6e5db9815d3b19ab0f9aa84e725f79a87650b
system.text.encodings.web 9.0.1/lib/netstandard2.0/System.Text.Encodings.Web.xml size:63180
system.text.encodings.web 9.0.1/lib/netstandard2.0/System.Text.Encodings.Web.xml sha3-512:b0aa5709e73cbcc6f4568b49f060652b6a118436051ffce7515b36946d73b04696482d5179e65a3b20a883549b29665c12968367c2bf26bb6bd14d4f360ce682
system.text.encodings.web 9.0.1/lib/netstandard2.0/System.Text.Encodings.Web.xml sha512:04fd344c5358e2ec1470519c760cc83c8bd2c83f919c5c432706f26227e20eb4a1f7aa7be481da64366320ad45594e45665246bda83f6a05e00c84594f7364f3
system.text.encodings.web 9.0.1/package/services/metadata/core-properties/322ef4a63d084690be89f0d1e63c0f6c.psmdcp size:918
system.text.encodings.web 9.0.1/package/services/metadata/core-properties/322ef4a63d084690be89f0d1e63c0f6c.psmdcp sha3-512:a1f64a4a498bbdfd04c23ee3ddb44c419d8108f4d1f936693e36ffa1d3e9705718c9274b1fc94197bcc863729945b1982cc80b5a32be635e0c37a31b6322a613
system.text.encodings.web 9.0.1/package/services/metadata/core-properties/322ef4a63d084690be89f0d1e63c0f6c.psmdcp sha512:c98e140c0b163755bca0028f048c7f53065f72e98130b3ecab97cbb6fdf11ab43af928e1f1cd0d7eea0a5ba0253f9a3700eb6159d1287426425b0648bd260479
system.text.encodings.web 9.0.1/runtimes/browser/lib/net8.0/System.Text.Encodings.Web.dll size:70952
system.text.encodings.web 9.0.1/runtimes/browser/lib/net8.0/System.Text.Encodings.Web.dll sha3-512:86cb71b1fdcfa24e8ae33dd18a440a4954b7c300c7323762317c493b0bf5daf1f5a3e1d20076927dc60f5980d5db5a3f000f2ad916f3be9677beb939b97c32fd
system.text.encodings.web 9.0.1/runtimes/browser/lib/net8.0/System.Text.Encodings.Web.dll sha512:13ecb52e5ee9c74429e7b52f061fd3cd3e61cd908c942e0b478f0dde644b65789b1029be97346376a70047cc43dc9793c57ad9400819373cdcf4572ae8ac5d2c
system.text.encodings.web 9.0.1/runtimes/browser/lib/net8.0/System.Text.Encodings.Web.xml size:108531
system.text.encodings.web 9.0.1/runtimes/browser/lib/net8.0/System.Text.Encodings.Web.xml sha3-512:d810dc35e683d0a83e19cedd495ecaeb656edbd1fa1c24a2a7ab5f64f986ab6180ac0767c2c36cb1bcc4b2eb261a09c5fe9ad8a21bfdfe0bc33ae489ecbabc77
system.text.encodings.web 9.0.1/runtimes/browser/lib/net8.0/System.Text.Encodings.Web.xml sha512:6e240903d3af90fcf0b06dea17a43178e58ec9bd6b0c115655326124f3cef52c881e9a61423dac4957b5ad5545047b428c66d69f011cd8d8662339643c5efd78
system.text.encodings.web 9.0.1/runtimes/browser/lib/net9.0/System.Text.Encodings.Web.dll size:70952
system.text.encodings.web 9.0.1/runtimes/browser/lib/net9.0/System.Text.Encodings.Web.dll sha3-512:3cc627cd040e09a0144b494e8972212769d71932633dbbd8bf83d10ed9c9f8b8cfa6ec665cdc35eca1d3576499b02e9e42390540919a1f39bc044a0af043b9ac
system.text.encodings.web 9.0.1/runtimes/browser/lib/net9.0/System.Text.Encodings.Web.dll sha512:7e16e0c2ee157a961778768e2e6bb4b1e61fc6f01782ef7b90a1856c2a8cfb41d89861adea254fae29ad7d5af5b1b13e61cf68c2132357bf7d9b84a3fa6f9e01
system.text.encodings.web 9.0.1/runtimes/browser/lib/net9.0/System.Text.Encodings.Web.xml size:108531
system.text.encodings.web 9.0.1/runtimes/browser/lib/net9.0/System.Text.Encodings.Web.xml sha3-512:d810dc35e683d0a83e19cedd495ecaeb656edbd1fa1c24a2a7ab5f64f986ab6180ac0767c2c36cb1bcc4b2eb261a09c5fe9ad8a21bfdfe0bc33ae489ecbabc77
system.text.encodings.web 9.0.1/runtimes/browser/lib/net9.0/System.Text.Encodings.Web.xml sha512:6e240903d3af90fcf0b06dea17a43178e58ec9bd6b0c115655326124f3cef52c881e9a61423dac4957b5ad5545047b428c66d69f011cd8d8662339643c5efd78
system.text.encodings.web 9.0.1/useSharedDesignerContext.txt size:0
system.text.encodings.web 9.0.1/useSharedDesignerContext.txt sha3-512:a69f73cca23a9ac5c8b567dc185a756e97c982164fe25859e0d1dcc1475c80a615b2123af1f5f94c11e3e9402c3ac558f500199d95b6d3e301758586281dcd26
system.text.encodings.web 9.0.1/useSharedDesignerContext.txt sha512:cf83e1357eefb8bdf1542850d66d8007d620e4050b5715dc83f4a921d36ce9ce47d0d13c5d85f2b0ff8318d2877eec2f63b931bd47417a81a538327af927da3e
```

## 5. Checksum commons

This sample day file holds the whole project graph in one file. A real day file holds the packages first published on one UTC day. Each package has five lines: its `packages.sum` facts, with the ID replaced by `sha512:` and the SHA-512 of the lower-case ID. The lines are ordered by hashed ID, then by version bytes, then in the fixed order size, package `sha3-512`, package `sha512`, `files.sum` `sha3-512`, `files.sum` `sha512`.

[`commons.txt`](commons.txt)

```text
# nuget-commons-day/v1
sha512:25a6dc2edde87f86055f09f20168ebeff6682563a60adad447c12781feba0054e87df9c21ad779c8d80708590447ebe1b9821c740881c542b487a3ff6e0d7f6c 13.0.3 size:2441966
sha512:25a6dc2edde87f86055f09f20168ebeff6682563a60adad447c12781feba0054e87df9c21ad779c8d80708590447ebe1b9821c740881c542b487a3ff6e0d7f6c 13.0.3 sha3-512:5eb8ef36384eec609f6881274e928ac1dc70d12f74436b808a6fcad0c2b3deb8397dfb8f818c95cb2c8c2c217937a0fed96dfa8cd8db9e59bcfa8b25e5865578
sha512:25a6dc2edde87f86055f09f20168ebeff6682563a60adad447c12781feba0054e87df9c21ad779c8d80708590447ebe1b9821c740881c542b487a3ff6e0d7f6c 13.0.3 sha512:99b252bc77d1c5f5f7b51fd4ea7d5653e9961d7b3061cf9207f8643a9c7cc9965eebc84d6467f2989bb4723b1a244915cc232a78f894e8b748ca882a7c89fb92
sha512:25a6dc2edde87f86055f09f20168ebeff6682563a60adad447c12781feba0054e87df9c21ad779c8d80708590447ebe1b9821c740881c542b487a3ff6e0d7f6c 13.0.3/files.sum sha3-512:53e41510c7ad313b84ba95896a031099ee7562ed0fefbc5cef9afcbdd3e7deabfd49ac40f214a4085e8ee6e0ee1f1236c5e39e6b964e7c0a2e9fa16b1d25580b
sha512:25a6dc2edde87f86055f09f20168ebeff6682563a60adad447c12781feba0054e87df9c21ad779c8d80708590447ebe1b9821c740881c542b487a3ff6e0d7f6c 13.0.3/files.sum sha512:bccda38ffef65814191cfe3d0ab05a67b9f24a4d780cb4c0aa2330c009b41859a855efd44eff5f7037bec642a30bafb5ed7d18aaaea97c3a0aaef773480e922c
sha512:4483b0e9e802d620604220fc98f55f905856facef4cdb429aa27cb543e50e610c888b37db961bcc317279cd3f4cdda9e91ca3eba9e6e810631bacd26242af7b5 9.0.1 size:293375
sha512:4483b0e9e802d620604220fc98f55f905856facef4cdb429aa27cb543e50e610c888b37db961bcc317279cd3f4cdda9e91ca3eba9e6e810631bacd26242af7b5 9.0.1 sha3-512:970c2b542300b5e77cfc58f5c077fbf7362d8157c4f8c7cb5d577ac83e66fd8dd6730af92b4b436a5c5fa74949965a45c7a4d2d4551551ad201c71772af92ac2
sha512:4483b0e9e802d620604220fc98f55f905856facef4cdb429aa27cb543e50e610c888b37db961bcc317279cd3f4cdda9e91ca3eba9e6e810631bacd26242af7b5 9.0.1 sha512:7f72944ebec565fc9e0624e610e919a2e6fd75af467cbb11fa8237aacb13f5f835cabede762823b5634f88764987c7171a193dd9113e34180d659f6aef3dcad4
sha512:4483b0e9e802d620604220fc98f55f905856facef4cdb429aa27cb543e50e610c888b37db961bcc317279cd3f4cdda9e91ca3eba9e6e810631bacd26242af7b5 9.0.1/files.sum sha3-512:90a869e1834f91ea48fb36cce96b28a026a8552616eb95b3c47c06fcb5d15229bb74bde7f258cb089e9cf26c91958912bfdbbc4e597278e2e5f673eb7be9e5f7
sha512:4483b0e9e802d620604220fc98f55f905856facef4cdb429aa27cb543e50e610c888b37db961bcc317279cd3f4cdda9e91ca3eba9e6e810631bacd26242af7b5 9.0.1/files.sum sha512:42639b7c675e6bd1e7c32c93beae2953ffd7c16d17a081b540d96b3699212497f598d93a4392b85a6b36d247ab0f1a59fee812071b376b770e1a2c642801db77
sha512:a722b14b0e56a838c06959827020a64b4c6d2137f3e8fa924746e70d385c031df5fe103deb440b5169ff2ff0b6453078a74c934349de5c84cd8d9b049cf860dd 9.0.1 size:1876612
sha512:a722b14b0e56a838c06959827020a64b4c6d2137f3e8fa924746e70d385c031df5fe103deb440b5169ff2ff0b6453078a74c934349de5c84cd8d9b049cf860dd 9.0.1 sha3-512:425e4c01b85da504888954ad77ed509d952fa838051ead1213fdbdeee3451d79f7fb756ad0f516900972da2aceadc5b8d474562c049a22d48adbccfe73fbd450
sha512:a722b14b0e56a838c06959827020a64b4c6d2137f3e8fa924746e70d385c031df5fe103deb440b5169ff2ff0b6453078a74c934349de5c84cd8d9b049cf860dd 9.0.1 sha512:8c4707c5f64f3a34e14faa0f8a2ec3cb10b4d785f8fe3aefdcb3eb1d89d5cf7905f58bbd1f56a5c0fc24ffdc355d66505b2cef88c3a8b20b2ea8585f7f92d16c
sha512:a722b14b0e56a838c06959827020a64b4c6d2137f3e8fa924746e70d385c031df5fe103deb440b5169ff2ff0b6453078a74c934349de5c84cd8d9b049cf860dd 9.0.1/files.sum sha3-512:8d5ad3b2f12a13c2e252e79934b48443018a16f43ab6bdd144bdbae3b007705cfae9267dca3a882a1091c116cf39f0aa4e1cf8f8f087df10cb454688c3e3eac6
sha512:a722b14b0e56a838c06959827020a64b4c6d2137f3e8fa924746e70d385c031df5fe103deb440b5169ff2ff0b6453078a74c934349de5c84cd8d9b049cf860dd 9.0.1/files.sum sha512:ac661844c55d28a694a070b68c2dc21edf654a3327b531cd4e01d51bfb9437a77a59e4893f9e8cf2d94bb1cb08502da6043dd8857a63ecaff0a661e7cbd094ee
sha512:aeda8b5e000de9417bafb9cfeb09af9729dda5175ecf86c4459bc631a50e6c98aab345b8f09ab22c6781830bddae4ce350b92046025ecbd6234a02f66e1232b6 9.0.1 size:223531
sha512:aeda8b5e000de9417bafb9cfeb09af9729dda5175ecf86c4459bc631a50e6c98aab345b8f09ab22c6781830bddae4ce350b92046025ecbd6234a02f66e1232b6 9.0.1 sha3-512:113fc03d277595ce5140bdd0a5daf430902b6894db86f80f1954560262be9d17965e067a08c4553779f4864ed7ff5ad532b3a7888b3611b55dd1680c980ac452
sha512:aeda8b5e000de9417bafb9cfeb09af9729dda5175ecf86c4459bc631a50e6c98aab345b8f09ab22c6781830bddae4ce350b92046025ecbd6234a02f66e1232b6 9.0.1 sha512:59f0fcd3a5f9b80d249b07b2669ff2774bad1c34e630fcbd7723599325c73204a6e2ed449aa3cd18f015c63dc342a086c2b4970792bda9c2e4a0d202e24924fc
sha512:aeda8b5e000de9417bafb9cfeb09af9729dda5175ecf86c4459bc631a50e6c98aab345b8f09ab22c6781830bddae4ce350b92046025ecbd6234a02f66e1232b6 9.0.1/files.sum sha3-512:e677f4a2ed2eeaf5e2a1b060614b06d8291a18bf78860471afee8c0e9fc8d36b96bf869d504d4e8c36e25f1cc590ee2b562a84e0dc2b046f007b330920ba6f19
sha512:aeda8b5e000de9417bafb9cfeb09af9729dda5175ecf86c4459bc631a50e6c98aab345b8f09ab22c6781830bddae4ce350b92046025ecbd6234a02f66e1232b6 9.0.1/files.sum sha512:dc7d5051608f13566e17426b176a8beae3749ce07dc914be6880823a5b6c7cd5fef2a8b665760d0d395cbc541197557c2daee5d2166b67125242222c4f19a4a4
```

### Identifier inputs

Packages are listed in day-file order. Hash exactly the UTF-8 text inside each code span, without quotes, a BOM or a trailing newline.

| Package | Digest input |
|---:|---|
| 1 | `newtonsoft.json` |
| 2 | `system.text.encodings.web` |
| 3 | `system.text.json` |
| 4 | `system.io.pipelines` |

## 6. Verification

The archive checks below cover the full downloads. The [global packages folder example](../README.md#global-packages-folder) separately checks which listed files NuGet stored locally, including the two nuspecs stored in lowercase.

All 16 archives matched their nuget.org catalog entries. All 517 uncompressed entries passed both digest checks and the byte count check. Each archive included `[Content_Types].xml`, `_rels/.rels`, a `.psmdcp` file and `.signature.p7s`. The 9 names containing `%2B` retain those literal characters. No names were decoded, renamed or excluded in these examples. No duplicate entry names were found.

### Supporting contents files

These files supply the remaining contents digests in the two dependency files. The packages occur only in dependency groups outside the project graph.

- [Microsoft.Bcl.AsyncInterfaces 9.0.1](packages/microsoft.bcl.asyncinterfaces/9.0.1/files.sum)
- [Microsoft.CSharp 4.3.0](packages/microsoft.csharp/4.3.0/files.sum)
- [NETStandard.Library 1.6.1](packages/netstandard.library/1.6.1/files.sum)
- [System.Buffers 4.5.1](packages/system.buffers/4.5.1/files.sum)
- [System.ComponentModel.TypeConverter 4.3.0](packages/system.componentmodel.typeconverter/4.3.0/files.sum)
- [System.Memory 4.5.5](packages/system.memory/4.5.5/files.sum)
- [System.Runtime.CompilerServices.Unsafe 6.0.0](packages/system.runtime.compilerservices.unsafe/6.0.0/files.sum)
- [System.Runtime.Serialization.Formatters 4.3.0](packages/system.runtime.serialization.formatters/4.3.0/files.sum)
- [System.Runtime.Serialization.Primitives 4.3.0](packages/system.runtime.serialization.primitives/4.3.0/files.sum)
- [System.Threading.Tasks.Extensions 4.5.4](packages/system.threading.tasks.extensions/4.5.4/files.sum)
- [System.ValueTuple 4.5.0](packages/system.valuetuple/4.5.0/files.sum)
- [System.Xml.XmlDocument 4.3.0](packages/system.xml.xmldocument/4.3.0/files.sum)

### Commands and results

Run [generate.py](generate.py) from this directory on Linux with Python 3, the .NET SDK, curl, Bash, jq, Info-ZIP, coreutils, sed and OpenSSL. The script restores in a temporary directory and downloads all archives separately. It also downloads one Python wheel from PyPI for the [`RECORD` example](../README.md#python-wheel-record). It runs [verify.sh](verify.sh) in that directory before publishing any examples.

```sh
python3 generate.py
```

The verifier extracts complete archives so that shell patterns cannot affect which entries are checked. It uses the registration leaf to find each catalog entry, decodes the base64 `packageHash` into hex and compares it with the output of `sha512sum`. It rebuilds the expected files and checks them byte for byte with `cmp`.

<details>
<summary>Full verification commands before the extraction example</summary>

```bash
#!/usr/bin/env bash
# Run in generate.py's staging directory, with the raw downloads and restore assets.
set -euo pipefail
export LC_ALL=C
mkdir checks
header='# nuget-checksum/v1'

sha2() { sha512sum | cut -d' ' -f1; }
sha3() { openssl dgst -sha3-512 | awk '{print $NF}'; }
compare() {
    echo "$header" > checks/expected
    cat "$1" >> checks/expected
    sort "$1" | sort -cu
    cmp checks/expected "$2"
}

# Repacked archives have the same IDs but deliberately different bytes. Only
# the generator's published inputs are compared with nuget.org.
repacked=false
if [[ ${1:-} == --repacked ]]; then
    repacked=true
    ln -s "$2" archives
    ln -s "$3/packages" packages
    ln -s "$3/packages.sum" packages.sum
fi
total=0
for folder in packages/*/*; do
    id=$(basename "$(dirname "$folder")")
    v=$(basename "$folder")
    target="$id $v"
    archive="archives/$id.$v.nupkg"
    contents="$folder/files.sum"
    extracted="checks/$id.$v"
    h2=$(sha2 < "$archive")
    h3=$(sha3 < "$archive")
    bytes=$(wc -c < "$archive")

    if $repacked; then
        unzip -Z1 "$archive" > checks/order
        [[ $(tail -3 checks/order | head -1) =~ ^[^/]+[.][Nn][Uu][Ss][Pp][Ee][Cc]$ ]]
        [[ $(tail -2 checks/order) == $'dependencies.sum\nfiles.sum' ]]
        [[ $(grep -cxF dependencies.sum checks/order) == 1 ]]
        [[ $(grep -cxF files.sum checks/order) == 1 ]]
        ! grep -qxF .signature.p7s checks/order || exit 1
        unzip -p "$archive" files.sum > checks/embedded
        cmp checks/embedded "$contents"
        contents=checks/embedded
        unzip -p "$archive" dependencies.sum | cmp - "$folder/dependencies.sum"
    else
        unzip -Z1 "$archive" > checks/order
        ! grep -Ex '(dependencies|packages|files)[.]sum' checks/order || exit 1
        registration="https://api.nuget.org/v3/registration5-gz-semver2/$id/$v.json"
        catalog=$(curl -fsSL --retry 3 --compressed "$registration" | jq -er .catalogEntry)
        [[ $catalog == https://api.nuget.org/v3/catalog0/* ]]
        curl -fsSL --retry 3 --compressed "$catalog" -o checks/catalog.json
        jq -e --arg id "$id" --arg v "$v" --argjson size "$bytes" '
            (.id | ascii_downcase) == $id and .version == $v and
            .packageSize == $size and .packageHashAlgorithm == "SHA512"
        ' checks/catalog.json > /dev/null
        hex=$(jq -er .packageHash checks/catalog.json | base64 -d | od -An -v -tx1 | tr -d ' \n')
        [[ $hex == "$h2" ]] || { echo "Catalog mismatch: $target" >&2; exit 1; }
    fi

    unzip -Z1 "$archive" | sed -e '/\/$/d' -e '/^files[.]sum$/d' | sort > checks/names
    sort -cu checks/names
    tr 'A-Z' 'a-z' < checks/names | sort | sort -cu
    unzip -q "$archive" -d "$extracted"
    while IFS= read -r entry; do
        file="$extracted/$entry"
        digest2=$(sha2 < "$file")
        digest3=$(sha3 < "$file")
        size=$(wc -c < "$file")
        echo "$target/$entry size:$size"
        echo "$target/$entry sha3-512:$digest3"
        echo "$target/$entry sha512:$digest2"
    done < checks/names > checks/entries
    compare checks/entries "$contents"
    count=$(wc -l < checks/names)
    total=$((total + count))
    $repacked || echo "$target | $count entries OK | catalog SHA-512 and size OK | $catalog"

    c2=$(sha2 < "$contents")
    c3=$(sha3 < "$contents")
    {
        echo "$target size:$bytes"
        echo "$target sha3-512:$h3"
        echo "$target sha512:$h2"
        echo "$target/files.sum sha3-512:$c3"
        echo "$target/files.sum sha512:$c2"
    } > "$extracted.facts"
done
echo "$total entries verified with sha512sum, openssl dgst -sha3-512 and wc -c"

# The actual dependency elements in both nuspecs use one line and bare x.y.z versions.
for deps in packages/*/*/dependencies.sum; do
    id=$(basename "$(dirname "$(dirname "$deps")")")
    v=$(basename "$(dirname "$deps")")
    sed -nE 's/^ *<dependency id="([^"]+)" version="([0-9.]+)".*/\1 \2/p' \
        checks/"$id.$v"/*.nuspec | tr '[:upper:]' '[:lower:]' | sort -t ' ' -k1,1 -k2,2 -u > checks/deps
    while read -r dep version; do
        cat "checks/$dep.$version.facts"
    done < checks/deps > checks/dependency
    compare checks/dependency "$deps"
    $repacked || echo "$deps OK ($(wc -l < checks/deps) dependencies)"
done

if $repacked; then
    while read -r id v; do
        grep -v ' sha3-512:' "checks/$id.$v.facts"
    done < <(awk '$3 ~ /^size:/ {print $1, $2}' packages.sum | sort -k1,1 -k2,2) > checks/project
    compare checks/project packages.sum
    echo "Repacked files.sum, dependencies.sum and packages.sum OK"
    exit 0
fi

jq -r '.libraries | to_entries[] | select(.value.type == "package") | .key | ascii_downcase' \
    project/obj/project.assets.json | tr / " " | sort -t ' ' -k1,1 -k2,2 > checks/graph
: > checks/project
: > checks/names
while read -r id v; do
    grep -v ' sha3-512:' "checks/$id.$v.facts" >> checks/project
    echo "sha512:$(printf '%s' "$id" | sha2) $v $id" >> checks/names
done < checks/graph
compare checks/project packages.sum
# A day file holds each package's five facts with the ID replaced by its SHA-512,
# ordered by hashed ID, then version bytes, then the fixed order of the facts.
{
    echo '# nuget-commons-day/v1'
    sort -t ' ' -k1,1 -k2,2 checks/names | while read -r name v id; do
        sed "s|^$id $v|$name $v|" "checks/$id.$v.facts"
    done
} | cmp - commons.txt
echo "packages.sum and commons.txt OK ($(wc -l < checks/graph) packages, five lines each)"
echo 'All files match byte for byte, including required sizes, target order and key order.'

# A wheel RECORD row is the path, sha256= with unpadded URL-safe base64, and the size.
wheel=$(echo archives/*.whl)
unzip -q "$wheel" -d checks/wheel
record=$(echo checks/wheel/*.dist-info/RECORD)
rows=0
while IFS=, read -r path digest size; do
    rows=$((rows + 1))
    if [[ $path == *.dist-info/RECORD ]]; then
        [[ -z $digest && -z $size ]]
        continue
    fi
    actual=$(openssl dgst -sha256 -binary "checks/wheel/$path" | base64 -w0 | tr '+/' '-_' | tr -d '=')
    [[ $digest == "sha256=$actual" ]] || { echo "RECORD digest mismatch: $path" >&2; exit 1; }
    [[ $size == "$(wc -c < "checks/wheel/$path")" ]] || { echo "RECORD size mismatch: $path" >&2; exit 1; }
done < "$record"
unzip -Z1 "$wheel" | sed '/\/$/d' | sort > checks/wheel-names
cut -d, -f1 "$record" | sort | cmp - checks/wheel-names
echo "$(basename "$wheel") RECORD OK ($rows rows, including its own row with no digest or size)"
```

</details>

```text
microsoft.bcl.asyncinterfaces 9.0.1 | 20 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2025.01.14.18.17.26/microsoft.bcl.asyncinterfaces.9.0.1.json
microsoft.csharp 4.3.0 | 53 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2018.12.18.00.01.21/microsoft.csharp.4.3.0.json
netstandard.library 1.6.1 | 7 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2018.12.18.01.02.51/netstandard.library.1.6.1.json
newtonsoft.json 13.0.3 | 24 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2023.03.08.07.46.17/newtonsoft.json.13.0.3.json
system.buffers 4.5.1 | 25 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2020.03.24.17.12.54/system.buffers.4.5.1.json
system.componentmodel.typeconverter 4.3.0 | 47 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2026.04.10.00.19.04/system.componentmodel.typeconverter.4.3.0.json
system.io.pipelines 9.0.1 | 22 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2025.01.14.18.46.16/system.io.pipelines.9.0.1.json
system.memory 4.5.5 | 17 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2022.05.26.19.32.05/system.memory.4.5.5.json
system.runtime.compilerservices.unsafe 6.0.0 | 19 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2021.11.08.06.35.52/system.runtime.compilerservices.unsafe.6.0.0.json
system.runtime.serialization.formatters 4.3.0 | 23 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2018.10.05.16.02.54/system.runtime.serialization.formatters.4.3.0.json
system.runtime.serialization.primitives 4.3.0 | 67 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2026.04.10.00.17.49/system.runtime.serialization.primitives.4.3.0.json
system.text.encodings.web 9.0.1 | 26 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2025.01.14.18.42.50/system.text.encodings.web.9.0.1.json
system.text.json 9.0.1 | 65 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2025.01.14.18.46.53/system.text.json.9.0.1.json
system.threading.tasks.extensions 4.5.4 | 31 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2020.03.24.17.11.58/system.threading.tasks.extensions.4.5.4.json
system.valuetuple 4.5.0 | 38 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2018.12.18.00.44.46/system.valuetuple.4.5.0.json
system.xml.xmldocument 4.3.0 | 33 entries OK | catalog SHA-512 and size OK | https://api.nuget.org/v3/catalog0/data/2026.04.10.00.18.29/system.xml.xmldocument.4.3.0.json
517 entries verified with sha512sum, openssl dgst -sha3-512 and wc -c
packages/newtonsoft.json/13.0.3/dependencies.sum OK (6 dependencies)
packages/system.text.json/9.0.1/dependencies.sum OK (8 dependencies)
packages.sum and commons.txt OK (4 packages, five lines each)
All files match byte for byte, including required sizes, target order and key order.
six-1.17.0-py2.py3-none-any.whl RECORD OK (6 rows, including its own row with no digest or size)
```

### Check an extracted folder with sha512sum

The verifier extracted Newtonsoft.Json 13.0.3 directly with `unzip`. The following commands start in the same staging directory.

```bash
cd checks/newtonsoft.json.13.0.3
cp ../../packages/newtonsoft.json/13.0.3/files.sum .
sed -nE 's|^newtonsoft.json 13.0.3/(.*) sha512:([0-9a-f]+)$|\2  \1|p' files.sum | sha512sum -c
```

```text
.signature.p7s: OK
LICENSE.md: OK
Newtonsoft.Json.nuspec: OK
README.md: OK
'[Content_Types].xml': OK
_rels/.rels: OK
lib/net20/Newtonsoft.Json.dll: OK
lib/net20/Newtonsoft.Json.xml: OK
lib/net35/Newtonsoft.Json.dll: OK
lib/net35/Newtonsoft.Json.xml: OK
lib/net40/Newtonsoft.Json.dll: OK
lib/net40/Newtonsoft.Json.xml: OK
lib/net45/Newtonsoft.Json.dll: OK
lib/net45/Newtonsoft.Json.xml: OK
lib/net6.0/Newtonsoft.Json.dll: OK
lib/net6.0/Newtonsoft.Json.xml: OK
lib/netstandard1.0/Newtonsoft.Json.dll: OK
lib/netstandard1.0/Newtonsoft.Json.xml: OK
lib/netstandard1.3/Newtonsoft.Json.dll: OK
lib/netstandard1.3/Newtonsoft.Json.xml: OK
lib/netstandard2.0/Newtonsoft.Json.dll: OK
lib/netstandard2.0/Newtonsoft.Json.xml: OK
package/services/metadata/core-properties/d209b95bc94842f88c554aec290ef888.psmdcp: OK
packageIcon.png: OK
```

All 24 entries passed. No entries were missing from the extracted folder.
