const {chromium}=require("playwright-core")
const fs=require("node:fs")
;(async()=>{
 const browser=await chromium.launch({executablePath:process.env.CHROMIUM})
 try{
 const page=await browser.newPage()
 const errors=[]
 page.on("pageerror",e=>errors.push(e.message))
 await page.goto("http://127.0.0.1:5189")
 await page.fill("input",fs.readFileSync(process.env.HOME+"/.config/starguide/keys/owner","utf8").trim())
 await page.click("button")
 await page.fill("input[name=p]","test")
 await page.getByText("Zmień projekt").click()
 await page.getByText("Skille",{exact:true}).click()
 await page.getByText("deploy",{exact:true}).waitFor({timeout:5000})
 await page.getByText("Pokaż treść").click()
 await page.locator("pre").filter({hasText:"make"}).waitFor({timeout:5000})
 await page.setViewportSize({width:390,height:844})
 if(await page.evaluate(()=>document.body.scrollWidth>innerWidth))throw Error("horizontal overflow")
 if(errors.length)throw Error(errors.join(","))
 console.log("Browser owner login, project switch, registry and mobile width OK")
 }finally{await browser.close()}
})()
